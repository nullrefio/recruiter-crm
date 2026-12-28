using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests.Webhooks;

public class TwilioWebhookParserTests
{
    private static Dictionary<string, string> Form(params (string Key, string Value)[] pairs)
        => pairs.ToDictionary(p => p.Key, p => p.Value);

    [Fact]
    public void ParseInbound_ATextFromAPhone_GivesTheNormalisedSenderAndTheBody()
    {
        var evt = TwilioWebhookParser.ParseInbound(Form(
            ("MessageSid", "SMin1"), ("From", "(404) 555-0123"), ("To", "+14045550100"), ("Body", "  Yes, tell me more  ")));

        Assert.NotNull(evt);
        Assert.Equal(ChannelConstants.Sms, evt.Channel);
        Assert.Equal("Twilio", evt.ProviderName);
        Assert.Equal("SMin1", evt.ProviderMessageId);
        Assert.Equal("+14045550123", evt.From);
        Assert.Equal("+14045550100", evt.To);
        Assert.Equal("Yes, tell me more", evt.Body);
    }

    [Fact]
    public void ParseInbound_OnlyTheOldSmsSid_StillGivesAnId()
    {
        var evt = TwilioWebhookParser.ParseInbound(Form(("SmsSid", "SMold"), ("From", "+14045550123"), ("Body", "hi")));

        Assert.Equal("SMold", evt!.ProviderMessageId);
    }

    [Theory]
    [InlineData("whatsapp:+14045550123")]
    [InlineData("12345")]
    [InlineData("ACME")]
    public void ParseInbound_ASenderThatIsNotAPhoneNumber_IsNull(string from)
    {
        Assert.Null(TwilioWebhookParser.ParseInbound(Form(("MessageSid", "SM1"), ("From", from), ("Body", "hi"))));
    }

    [Fact]
    public void ParseInbound_NoSidOrNoSender_IsNull()
    {
        Assert.Null(TwilioWebhookParser.ParseInbound(Form(("From", "+14045550123"), ("Body", "hi"))));
        Assert.Null(TwilioWebhookParser.ParseInbound(Form(("MessageSid", "SM1"), ("Body", "hi"))));
    }

    [Fact]
    public void ParseInbound_AMediaOnlyMessage_GetsAPlaceholderBody()
    {
        var evt = TwilioWebhookParser.ParseInbound(Form(("MessageSid", "SM1"), ("From", "+14045550123"), ("Body", ""), ("NumMedia", "1")));

        Assert.NotNull(evt);
        Assert.False(string.IsNullOrWhiteSpace(evt.Body));
    }

    [Fact]
    public void ParseInbound_AVeryLongBody_IsCut()
    {
        var evt = TwilioWebhookParser.ParseInbound(Form(("MessageSid", "SM1"), ("From", "+14045550123"), ("Body", new string('x', 10000))));

        Assert.Equal(TwilioWebhookParser.MaxBodyLength, evt!.Body.Length);
    }

    [Theory]
    [InlineData("queued", MessageStatusConstants.Queued)]
    [InlineData("accepted", MessageStatusConstants.Queued)]
    [InlineData("sending", MessageStatusConstants.Queued)]
    [InlineData("sent", MessageStatusConstants.Sent)]
    [InlineData("delivered", MessageStatusConstants.Delivered)]
    [InlineData("read", MessageStatusConstants.Delivered)]
    [InlineData("undelivered", MessageStatusConstants.Failed)]
    [InlineData("failed", MessageStatusConstants.Failed)]
    [InlineData("DELIVERED", MessageStatusConstants.Delivered)]
    public void ParseStatus_MapsTwilioStatusesOntoOurs(string twilio, MessageStatusConstants expected)
    {
        var evt = TwilioWebhookParser.ParseStatus(Form(("MessageSid", "SM1"), ("MessageStatus", twilio)));

        Assert.NotNull(evt);
        Assert.Equal(expected, evt.Status);
        Assert.Equal("SM1", evt.ProviderMessageId);
        Assert.Equal("Twilio", evt.ProviderName);
        Assert.Equal(DeliverySignalConstants.Unknown, evt.Signal);
    }

    [Theory]
    [InlineData("receiving")]
    [InlineData("received")]
    [InlineData("whatever")]
    public void ParseStatus_AStatusWeDoNotActOn_IsNull(string twilio)
    {
        Assert.Null(TwilioWebhookParser.ParseStatus(Form(("MessageSid", "SM1"), ("MessageStatus", twilio))));
    }

    [Fact]
    public void ParseStatus_NoSidOrNoStatus_IsNull()
    {
        Assert.Null(TwilioWebhookParser.ParseStatus(Form(("MessageStatus", "sent"))));
        Assert.Null(TwilioWebhookParser.ParseStatus(Form(("MessageSid", "SM1"))));
    }

    [Fact]
    public void ParseStatus_AFailureWithACode_KeepsTheCode()
    {
        var evt = TwilioWebhookParser.ParseStatus(Form(("MessageSid", "SM1"), ("MessageStatus", "undelivered"), ("ErrorCode", "30003")));

        Assert.Equal(MessageStatusConstants.Failed, evt!.Status);
        Assert.Equal("Twilio30003", evt.ErrorCode);
        Assert.Equal(DeliverySignalConstants.Unknown, evt.Signal);
    }

    [Fact]
    public void ParseStatus_Error21610_SignalsAnOptOut()
    {
        var evt = TwilioWebhookParser.ParseStatus(Form(("MessageSid", "SM1"), ("MessageStatus", "failed"), ("ErrorCode", "21610")));

        Assert.Equal(DeliverySignalConstants.OptedOut, evt!.Signal);
        Assert.Equal(MessageStatusConstants.Failed, evt.Status);
    }
}
