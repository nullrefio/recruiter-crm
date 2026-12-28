using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests.Webhooks;

public class SesNotificationParserTests
{
    private static string Event(string kind, string extra = "", string messageId = "ses-msg-1")
        => "{\"eventType\":\"" + kind + "\",\"mail\":{\"messageId\":\"" + messageId + "\",\"source\":\"jobs@example.com\",\"destination\":[\"pat@example.com\"]}" + extra + "}";

    [Fact]
    public void Parse_Delivery_IsADeliveredStatusForTheMessageId()
    {
        var parsed = SesNotificationParser.Parse(Event("Delivery", ",\"delivery\":{\"recipients\":[\"pat@example.com\"]}"));

        Assert.Null(parsed.Inbound);
        Assert.NotNull(parsed.Delivery);
        Assert.Equal("SES", parsed.Delivery.ProviderName);
        Assert.Equal("ses-msg-1", parsed.Delivery.ProviderMessageId);
        Assert.Equal(MessageStatusConstants.Delivered, parsed.Delivery.Status);
        Assert.Equal(DeliverySignalConstants.Unknown, parsed.Delivery.Signal);
    }

    [Fact]
    public void Parse_TheLegacyNotificationTypeField_Works()
    {
        var parsed = SesNotificationParser.Parse("{\"notificationType\":\"Delivery\",\"mail\":{\"messageId\":\"m1\"}}");

        Assert.Equal(MessageStatusConstants.Delivered, parsed.Delivery!.Status);
    }

    [Fact]
    public void Parse_Send_IsASentStatus()
    {
        Assert.Equal(MessageStatusConstants.Sent, SesNotificationParser.Parse(Event("Send")).Delivery!.Status);
    }

    [Fact]
    public void Parse_APermanentBounce_FailsTheMessageAndSignalsAHardBounce()
    {
        var parsed = SesNotificationParser.Parse(Event("Bounce",
            ",\"bounce\":{\"bounceType\":\"Permanent\",\"bounceSubType\":\"General\",\"bouncedRecipients\":[{\"emailAddress\":\"pat@example.com\",\"diagnosticCode\":\"smtp; 550 5.1.1 user unknown\"}]}"));

        var delivery = parsed.Delivery!;
        Assert.Equal(MessageStatusConstants.Failed, delivery.Status);
        Assert.Equal(DeliverySignalConstants.HardBounce, delivery.Signal);
        Assert.Equal("Bounce:Permanent:General", delivery.ErrorCode);
        Assert.Equal("smtp; 550 5.1.1 user unknown", delivery.ErrorMessage);
    }

    [Fact]
    public void Parse_ATransientBounce_FailsTheMessageWithoutAHardBounceSignal()
    {
        var parsed = SesNotificationParser.Parse(Event("Bounce", ",\"bounce\":{\"bounceType\":\"Transient\",\"bounceSubType\":\"MailboxFull\"}"));

        Assert.Equal(MessageStatusConstants.Failed, parsed.Delivery!.Status);
        Assert.Equal(DeliverySignalConstants.Unknown, parsed.Delivery.Signal);
        Assert.Equal("Bounce:Transient:MailboxFull", parsed.Delivery.ErrorCode);
    }

    [Fact]
    public void Parse_AComplaint_IsASignalOnly_NoStatusChange()
    {
        var parsed = SesNotificationParser.Parse(Event("Complaint", ",\"complaint\":{}"));

        Assert.Equal(MessageStatusConstants.Unknown, parsed.Delivery!.Status);
        Assert.Equal(DeliverySignalConstants.Complaint, parsed.Delivery.Signal);
    }

    [Fact]
    public void Parse_Reject_FailsTheMessage()
    {
        var parsed = SesNotificationParser.Parse(Event("Reject"));

        Assert.Equal(MessageStatusConstants.Failed, parsed.Delivery!.Status);
        Assert.Equal("Reject", parsed.Delivery.ErrorCode);
    }

    [Theory]
    [InlineData("Open")]
    [InlineData("Click")]
    [InlineData("DeliveryDelay")]
    [InlineData("Rendering Failure")]
    public void Parse_EventsWeDoNotActOn_AreNothing(string kind)
    {
        var parsed = SesNotificationParser.Parse(Event(kind));

        Assert.Null(parsed.Delivery);
        Assert.Null(parsed.Inbound);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"eventType\":\"Delivery\"}")]
    [InlineData("{\"eventType\":\"Delivery\",\"mail\":{}}")]
    public void Parse_UnreadableOrIncomplete_IsNothingAndNeverThrows(string? json)
    {
        var parsed = SesNotificationParser.Parse(json);

        Assert.Null(parsed.Delivery);
        Assert.Null(parsed.Inbound);
    }

    [Fact]
    public void Parse_ReceivedMail_IsAnInboundEmailWithTheSenderSubjectAndText()
    {
        var json = "{\"notificationType\":\"Received\",\"mail\":{\"messageId\":\"in-1\",\"source\":\"bounce@example.net\",\"destination\":[\"jobs@crm.example.com\"],"
                   + "\"commonHeaders\":{\"from\":[\"Pat Prospect <Pat@Example.com>\"],\"subject\":\"Re: New roles\"}},"
                   + "\"content\":\"From: Pat Prospect <pat@example.com>\\r\\nSubject: Re: New roles\\r\\nContent-Type: text/plain; charset=UTF-8\\r\\n\\r\\nYes, please call me.\\r\\n\"}";

        var parsed = SesNotificationParser.Parse(json);

        Assert.Null(parsed.Delivery);
        var inbound = parsed.Inbound!;
        Assert.Equal(ChannelConstants.Email, inbound.Channel);
        Assert.Equal("SES", inbound.ProviderName);
        Assert.Equal("in-1", inbound.ProviderMessageId);
        Assert.Equal("pat@example.com", inbound.From);
        Assert.Equal("jobs@crm.example.com", inbound.To);
        Assert.Equal("Re: New roles", inbound.Subject);
        Assert.Equal("Yes, please call me.", inbound.Body);
    }

    [Fact]
    public void Parse_ReceivedMailWithoutContent_StillRecordsWhoWroteWithAPlaceholderBody()
    {
        var json = "{\"notificationType\":\"Received\",\"mail\":{\"messageId\":\"in-2\",\"source\":\"pat@example.com\"}}";

        var inbound = SesNotificationParser.Parse(json).Inbound!;

        Assert.Equal("pat@example.com", inbound.From);
        Assert.False(string.IsNullOrWhiteSpace(inbound.Body));
    }

    [Fact]
    public void Parse_ReceivedMailFromSomethingThatIsNotAnAddress_IsNothing()
    {
        var json = "{\"notificationType\":\"Received\",\"mail\":{\"messageId\":\"in-3\",\"source\":\"not an address\"}}";

        Assert.Null(SesNotificationParser.Parse(json).Inbound);
    }

    [Theory]
    [InlineData("Pat <pat@example.com>", "pat@example.com")]
    [InlineData("\"Prospect, Pat\" <pat@example.com>", "pat@example.com")]
    [InlineData("pat@example.com", "pat@example.com")]
    [InlineData("  pat@example.com ", "pat@example.com")]
    [InlineData(null, null)]
    public void AddressOf_PullsTheAddressOutOfAHeader(string? header, string? expected)
    {
        Assert.Equal(expected, SesNotificationParser.AddressOf(header));
    }
}
