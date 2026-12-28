namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests;

public class SenderSelectionTests
{
    private readonly FakeSender _logOnly = new("LogOnly");
    private readonly FakeSender _sms = new("Twilio");
    private readonly FakeSender _email = new("SES");

    private MessageSenderSelector Selector() => new(_logOnly, _sms, _email);

    [Theory]
    [InlineData(ChannelConstants.Sms)]
    [InlineData(ChannelConstants.Email)]
    [InlineData(ChannelConstants.Unknown)]
    public void Select_SwitchOff_IsAlwaysTheLogOnlySender(ChannelConstants channel)
    {
        Assert.Same(_logOnly, Selector().Select(channel, enabled: false));
    }

    [Fact]
    public void Select_SwitchOn_IsTheRealSenderForThatChannel()
    {
        Assert.Same(_sms, Selector().Select(ChannelConstants.Sms, enabled: true));
        Assert.Same(_email, Selector().Select(ChannelConstants.Email, enabled: true));
    }

    [Fact]
    public void Select_SwitchOnForAChannelThatHasNoProvider_FallsBackToLogOnly()
    {
        Assert.Same(_logOnly, Selector().Select(ChannelConstants.Unknown, enabled: true));
    }

    [Fact]
    public async Task LogOnly_ReportsSuccessWithASyntheticId_AndSendsNothingAnywhere()
    {
        var settings = new MessagingSettings();
        var sender = new LogOnlyMessageSender(NullLoggerFactory.Instance, settings);
        var id = Guid.NewGuid();

        var result = await sender.Send(new OutboundMessage { MessageId = id, Channel = ChannelConstants.Sms, To = "+14045550123", Body = "x" });

        Assert.True(result.Succeeded);
        Assert.Equal($"logonly-{id:N}", result.ProviderMessageId);
        Assert.Equal("LogOnly", sender.Name);
    }

    [Fact]
    public void LogOnly_FromAddress_UsesTheConfiguredSenderWhenThereIsOne_AndAPlaceholderWhenNot()
    {
        var empty = new LogOnlyMessageSender(NullLoggerFactory.Instance, new MessagingSettings());
        var settings = new MessagingSettings();
        settings.Twilio.FromNumber = "+14045550100";
        settings.Email.FromAddress = "jobs@example.com";
        var configured = new LogOnlyMessageSender(NullLoggerFactory.Instance, settings);

        Assert.Equal("log-only", empty.FromAddress(ChannelConstants.Sms));
        Assert.Equal("log-only", empty.FromAddress(ChannelConstants.Email));
        Assert.Equal("+14045550100", configured.FromAddress(ChannelConstants.Sms));
        Assert.Equal("jobs@example.com", configured.FromAddress(ChannelConstants.Email));
    }

    [Fact]
    public void Constructor_RefusesNulls()
    {
        Assert.Throws<ArgumentNullException>(() => new MessageSenderSelector(null!, _sms, _email));
        Assert.Throws<ArgumentNullException>(() => new MessageSenderSelector(_logOnly, null!, _email));
        Assert.Throws<ArgumentNullException>(() => new MessageSenderSelector(_logOnly, _sms, null!));
    }
}
