using System.Net;
using System.Text;
using Nullref.RecruiterCrm.Integrations.Messaging.Twilio;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests;

public class TwilioSmsSenderTests
{
    private readonly StubHttpHandler _handler = new();

    private static MessagingSettings Configured(Action<TwilioSettings>? tweak = null)
    {
        var settings = new MessagingSettings();
        settings.Twilio.AccountSid = "AC123";
        settings.Twilio.AuthToken = "token-secret";
        settings.Twilio.FromNumber = "+14045550100";
        tweak?.Invoke(settings.Twilio);
        return settings;
    }

    private TwilioSmsSender Sender(MessagingSettings settings)
        => new(NullLoggerFactory.Instance, new StubHttpClientFactory(_handler), settings);

    private static OutboundMessage Sms(string body = "Hi Pat. Reply STOP to opt out.")
        => new() { MessageId = Guid.NewGuid(), Channel = ChannelConstants.Sms, To = "+14045550123", From = "+14045550100", Body = body };

    [Fact]
    public async Task Send_Success_ReturnsTheSidAndPostsTheFormWithBasicAuth()
    {
        _handler.Status = HttpStatusCode.Created;
        _handler.ResponseBody = "{\"sid\":\"SM999\",\"status\":\"queued\"}";

        var result = await Sender(Configured()).Send(Sms("Hello there"));

        Assert.True(result.Succeeded);
        Assert.Equal("SM999", result.ProviderMessageId);

        var seen = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Post, seen.Request.Method);
        Assert.Equal("https://api.twilio.com/2010-04-01/Accounts/AC123/Messages.json", seen.Request.RequestUri!.ToString());
        Assert.Equal("Basic", seen.Request.Headers.Authorization!.Scheme);
        Assert.Equal("AC123:token-secret", Encoding.UTF8.GetString(Convert.FromBase64String(seen.Request.Headers.Authorization.Parameter!)));
        Assert.Contains("To=%2B14045550123", seen.Body);
        Assert.Contains("From=%2B14045550100", seen.Body);
        Assert.Contains("Body=Hello+there", seen.Body);
        Assert.DoesNotContain("MessagingServiceSid", seen.Body);
        Assert.DoesNotContain("StatusCallback", seen.Body);
    }

    [Fact]
    public async Task Send_WithAMessagingService_UsesItInsteadOfFrom()
    {
        _handler.ResponseBody = "{\"sid\":\"SM1\"}";

        await Sender(Configured(t => { t.MessagingServiceSid = "MG42"; t.StatusCallbackUrl = "https://crm.example.com/hooks/twilio"; })).Send(Sms());

        var body = Assert.Single(_handler.Requests).Body;
        Assert.Contains("MessagingServiceSid=MG42", body);
        Assert.DoesNotContain("From=", body);
        Assert.Contains("StatusCallback=https%3A%2F%2Fcrm.example.com%2Fhooks%2Ftwilio", body);
    }

    [Fact]
    public async Task Send_NotConfigured_FailsWithoutAnyHttpCall()
    {
        var result = await Sender(new MessagingSettings()).Send(Sms());

        Assert.False(result.Succeeded);
        Assert.Equal("NotConfigured", result.ErrorCode);
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public async Task Send_ProviderRejects_ReturnsTheTwilioCodeAndMessage()
    {
        _handler.Status = HttpStatusCode.BadRequest;
        _handler.ResponseBody = "{\"code\":21211,\"message\":\"The 'To' number is not a valid phone number.\",\"status\":400}";

        var result = await Sender(Configured()).Send(Sms());

        Assert.False(result.Succeeded);
        Assert.Equal("Twilio21211", result.ErrorCode);
        Assert.Equal("The 'To' number is not a valid phone number.", result.ErrorMessage);
        Assert.Null(result.ProviderMessageId);
    }

    [Fact]
    public async Task Send_ErrorWithAnUnreadableBody_FallsBackToTheHttpStatus()
    {
        _handler.Status = HttpStatusCode.BadGateway;
        _handler.ResponseBody = "<html>oops</html>";

        var result = await Sender(Configured()).Send(Sms());

        Assert.False(result.Succeeded);
        Assert.Equal("Http502", result.ErrorCode);
    }

    [Fact]
    public async Task Send_SuccessWithoutASid_IsAFailure()
    {
        _handler.ResponseBody = "{}";

        var result = await Sender(Configured()).Send(Sms());

        Assert.False(result.Succeeded);
        Assert.Equal("BadResponse", result.ErrorCode);
    }

    [Fact]
    public async Task Send_NetworkFailure_IsAFailureNotAnException_AndLeaksNoSecret()
    {
        _handler.Throw = new HttpRequestException("connection refused to https://api.twilio.com for token-secret");

        var result = await Sender(Configured()).Send(Sms());

        Assert.False(result.Succeeded);
        Assert.Equal("Exception", result.ErrorCode);
        Assert.DoesNotContain("token-secret", result.ErrorMessage);
    }

    [Fact]
    public async Task Send_WrongChannel_IsRefused()
    {
        var message = new OutboundMessage { MessageId = Guid.NewGuid(), Channel = ChannelConstants.Email, To = "a@example.com", Body = "x" };

        var result = await Sender(Configured()).Send(message);

        Assert.Equal("WrongChannel", result.ErrorCode);
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public async Task Send_BodyOverTheTwilioLimit_IsRefusedBeforeTheCall()
    {
        var result = await Sender(Configured()).Send(Sms(new string('x', TwilioSmsSender.MaxBodyLength + 1)));

        Assert.Equal("BodyTooLong", result.ErrorCode);
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public void FromAddress_PrefersTheNumberThenTheMessagingService()
    {
        Assert.Equal("+14045550100", Sender(Configured()).FromAddress(ChannelConstants.Sms));
        Assert.Equal("MG42", Sender(Configured(t => { t.FromNumber = ""; t.MessagingServiceSid = "MG42"; })).FromAddress(ChannelConstants.Sms));
        Assert.Equal("twilio", Sender(new MessagingSettings()).FromAddress(ChannelConstants.Sms));
    }
}
