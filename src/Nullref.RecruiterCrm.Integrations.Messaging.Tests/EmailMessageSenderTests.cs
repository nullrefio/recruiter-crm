using Nullref.RecruiterCrm.Integrations.Messaging.Email;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests;

public class EmailMessageSenderTests
{
    private sealed class RecordingTransport : IEmailTransport
    {
        public string Name => "Recording";
        public bool IsConfigured => true;
        public List<OutboundMessage> Sent { get; } = [];
        public Exception? Throw { get; set; }

        public Task<SendResult> Send(OutboundMessage message)
        {
            Sent.Add(message);
            if (Throw is not null) throw Throw;
            return Task.FromResult(SendResult.Success("rec-1"));
        }
    }

    private readonly RecordingTransport _transport = new();

    private EmailMessageSender Sender()
    {
        var settings = new MessagingSettings();
        settings.Email.FromAddress = "jobs@example.com";
        return new EmailMessageSender(NullLoggerFactory.Instance, _transport, settings);
    }

    private static OutboundMessage Email()
        => new()
        {
            MessageId = Guid.NewGuid(),
            Channel = ChannelConstants.Email,
            To = "pat@example.com",
            Subject = "Hello",
            Body = "Body",
            UnsubscribeUrl = "https://crm.example.com/unsubscribe/abc",
        };

    [Fact]
    public async Task Send_ValidEmail_GoesToTheTransport()
    {
        var result = await Sender().Send(Email());

        Assert.True(result.Succeeded);
        Assert.Single(_transport.Sent);
    }

    [Fact]
    public async Task Send_WithoutAnUnsubscribeLink_IsRefusedAndNeverReachesTheTransport()
    {
        var message = new OutboundMessage
        {
            MessageId = Guid.NewGuid(),
            Channel = ChannelConstants.Email,
            To = "pat@example.com",
            Subject = "Hello",
            Body = "Body",
            UnsubscribeUrl = null,
        };

        var result = await Sender().Send(message);

        Assert.False(result.Succeeded);
        Assert.Equal("MissingUnsubscribe", result.ErrorCode);
        Assert.Empty(_transport.Sent);
    }

    [Theory]
    [InlineData("pat@example.com\r\nBcc: someone@example.com", "Hello")]
    [InlineData("pat@example.com", "Hello\nBcc: someone@example.com")]
    public async Task Send_LineBreakInARecipientOrSubject_IsRefused(string to, string subject)
    {
        var message = new OutboundMessage
        {
            MessageId = Guid.NewGuid(),
            Channel = ChannelConstants.Email,
            To = to,
            Subject = subject,
            Body = "Body",
            UnsubscribeUrl = "https://x/u",
        };

        var result = await Sender().Send(message);

        Assert.Equal("BadRequest", result.ErrorCode);
        Assert.Empty(_transport.Sent);
    }

    [Fact]
    public async Task Send_WrongChannel_IsRefused()
    {
        var message = new OutboundMessage { MessageId = Guid.NewGuid(), Channel = ChannelConstants.Sms, To = "+14045550123", Body = "x" };

        var result = await Sender().Send(message);

        Assert.Equal("WrongChannel", result.ErrorCode);
        Assert.Empty(_transport.Sent);
    }

    [Fact]
    public async Task Send_TransportThatThrows_IsContained()
    {
        _transport.Throw = new InvalidOperationException("broken");

        var result = await Sender().Send(Email());

        Assert.False(result.Succeeded);
        Assert.Equal("Exception", result.ErrorCode);
    }

    [Fact]
    public void NameAndFromAddress_ComeFromTheTransportAndSettings()
    {
        Assert.Equal("Recording", Sender().Name);
        Assert.Equal("jobs@example.com", Sender().FromAddress(ChannelConstants.Email));
    }
}
