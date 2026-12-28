using Microsoft.Extensions.Configuration;

namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class MessagingSettingsTests
{
    private static MessagingSettings Load(params (string Key, string? Value)[] pairs)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(pairs.Select(p => new KeyValuePair<string, string?>(p.Key, p.Value)))
            .Build();
        return MessagingSettings.FromConfiguration(configuration);
    }

    [Fact]
    public void NothingConfigured_BothKillSwitchesAreOff()
    {
        var settings = Load();

        Assert.False(settings.SmsEnabled);
        Assert.False(settings.EmailEnabled);
        Assert.False(settings.Twilio.IsConfigured);
        Assert.False(settings.Email.IsConfigured);
        Assert.False(settings.CanBuildUnsubscribeLink);
    }

    [Fact]
    public void KillSwitches_AreIndependent()
    {
        var sms = Load(("Messaging:SmsEnabled", "true"));
        var email = Load(("Messaging:EmailEnabled", "TRUE"));

        Assert.True(sms.SmsEnabled);
        Assert.False(sms.EmailEnabled);
        Assert.False(email.SmsEnabled);
        Assert.True(email.EmailEnabled);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("yes")]
    [InlineData("on")]
    [InlineData("tru")]
    [InlineData("")]
    [InlineData(null)]
    public void KillSwitch_AnythingButTheWordTrue_StaysOff(string? value)
    {
        var settings = Load(("Messaging:SmsEnabled", value), ("Messaging:EmailEnabled", value));

        Assert.False(settings.SmsEnabled);
        Assert.False(settings.EmailEnabled);
    }

    [Fact]
    public void Numbers_AreClampedAndFallBackWhenMalformed()
    {
        Assert.Equal(5, Load().DispatchIntervalMinutes);
        Assert.Equal(100, Load().DispatchBatchSize);
        Assert.Equal(5, Load(("Messaging:DispatchIntervalMinutes", "soon")).DispatchIntervalMinutes);
        Assert.Equal(1, Load(("Messaging:DispatchIntervalMinutes", "0")).DispatchIntervalMinutes);
        Assert.Equal(MessagingSettings.MaxDispatchBatchSize, Load(("Messaging:DispatchBatchSize", "999999")).DispatchBatchSize);
    }

    [Fact]
    public void Values_AreTrimmedAndTheBaseUrlLosesItsTrailingSlash()
    {
        var settings = Load(
            ("Messaging:PublicBaseUrl", " https://crm.example.com/ "),
            ("Messaging:PostalAddress", "  100 Main St  "),
            ("Messaging:UnsubscribeSigningKey", new string('k', UnsubscribeToken.MinKeyLength)));

        Assert.Equal("https://crm.example.com", settings.PublicBaseUrl);
        Assert.Equal("100 Main St", settings.PostalAddress);
        Assert.True(settings.CanBuildUnsubscribeLink);
    }

    [Fact]
    public void UnsubscribeLink_RejectsAShortKey()
    {
        var settings = Load(("Messaging:PublicBaseUrl", "https://crm.example.com"), ("Messaging:UnsubscribeSigningKey", "short"));

        Assert.False(settings.CanBuildUnsubscribeLink);
    }

    [Fact]
    public void Twilio_NeedsASidTokenAndASender()
    {
        Assert.False(Load(("Messaging:Twilio:AccountSid", "AC1"), ("Messaging:Twilio:AuthToken", "t")).Twilio.IsConfigured);
        Assert.True(Load(("Messaging:Twilio:AccountSid", "AC1"), ("Messaging:Twilio:AuthToken", "t"), ("Messaging:Twilio:FromNumber", "+14045550100")).Twilio.IsConfigured);
        Assert.True(Load(("Messaging:Twilio:AccountSid", "AC1"), ("Messaging:Twilio:AuthToken", "t"), ("Messaging:Twilio:MessagingServiceSid", "MG1")).Twilio.IsConfigured);
    }

    [Fact]
    public void Email_NeedsKeysAndAFromAddress_AndDefaultsTheRegion()
    {
        var empty = Load();
        var full = Load(
            ("Messaging:Email:AccessKeyId", "AKID"),
            ("Messaging:Email:SecretAccessKey", "secret"),
            ("Messaging:Email:FromAddress", "jobs@example.com"));

        Assert.Equal("us-east-1", empty.Email.Region);
        Assert.False(empty.Email.IsConfigured);
        Assert.True(full.Email.IsConfigured);
    }

    [Fact]
    public void NullConfiguration_GivesDefaults()
    {
        var settings = MessagingSettings.FromConfiguration(null!);

        Assert.False(settings.SmsEnabled);
        Assert.False(settings.EmailEnabled);
    }

    [Fact]
    public void Webhooks_NothingConfigured_NoUrlsNoTopicAndDefaultRateLimits()
    {
        var settings = Load();

        Assert.Equal(string.Empty, settings.Twilio.InboundUrl);
        Assert.Equal(string.Empty, settings.Twilio.StatusCallbackUrl);
        Assert.Equal(string.Empty, settings.Email.SnsTopicArn);
        Assert.Equal(120, settings.WebhookRateLimitPerMinute);
        Assert.Equal(30, settings.UnsubscribeRateLimitPerMinute);
    }

    [Fact]
    public void Webhooks_UrlsAndTopicAreReadTrimmedAndKeptExactly()
    {
        var settings = Load(
            ("Messaging:Twilio:InboundUrl", " https://crm.example.com/api/v1/webhook/twilio/inbound?x=1 "),
            ("Messaging:Twilio:StatusCallbackUrl", "https://crm.example.com/api/v1/webhook/twilio/status"),
            ("Messaging:Email:SnsTopicArn", " arn:aws:sns:us-east-1:123456789012:crm-email "));

        // Not trimmed of a trailing slash or a query string: Twilio signs the exact URL it called.
        Assert.Equal("https://crm.example.com/api/v1/webhook/twilio/inbound?x=1", settings.Twilio.InboundUrl);
        Assert.Equal("https://crm.example.com/api/v1/webhook/twilio/status", settings.Twilio.StatusCallbackUrl);
        Assert.Equal("arn:aws:sns:us-east-1:123456789012:crm-email", settings.Email.SnsTopicArn);
    }

    [Fact]
    public void RateLimits_AreClampedAndFallBackWhenMalformed()
    {
        Assert.Equal(120, Load(("Messaging:WebhookRateLimitPerMinute", "lots")).WebhookRateLimitPerMinute);
        Assert.Equal(1, Load(("Messaging:WebhookRateLimitPerMinute", "0")).WebhookRateLimitPerMinute);
        Assert.Equal(MessagingSettings.MaxRateLimitPerMinute, Load(("Messaging:UnsubscribeRateLimitPerMinute", "99999999")).UnsubscribeRateLimitPerMinute);
        Assert.Equal(7, Load(("Messaging:UnsubscribeRateLimitPerMinute", "7")).UnsubscribeRateLimitPerMinute);
    }
}
