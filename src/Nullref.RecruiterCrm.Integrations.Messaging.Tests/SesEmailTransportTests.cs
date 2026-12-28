using System.Net;
using System.Text.Json;
using Nullref.RecruiterCrm.Integrations.Messaging.Email;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests;

public class SesEmailTransportTests
{
    private readonly StubHttpHandler _handler = new();
    private static readonly DateTime Clock = new(2026, 1, 15, 14, 0, 0, DateTimeKind.Utc);

    private static MessagingSettings Configured(Action<EmailSettings>? tweak = null)
    {
        var settings = new MessagingSettings();
        settings.Email.AccessKeyId = "AKIDTEST";
        settings.Email.SecretAccessKey = "secret-key-value";
        settings.Email.FromAddress = "jobs@example.com";
        tweak?.Invoke(settings.Email);
        return settings;
    }

    private SesEmailTransport Transport(MessagingSettings settings)
        => new(NullLoggerFactory.Instance, new StubHttpClientFactory(_handler), settings, () => Clock);

    private static OutboundMessage Email()
        => new()
        {
            MessageId = Guid.NewGuid(),
            Channel = ChannelConstants.Email,
            To = "pat@example.com",
            From = "jobs@example.com",
            Subject = "New roles",
            Body = "Hello Pat\n\n100 Main St\nUnsubscribe: https://crm.example.com/unsubscribe/abc",
            UnsubscribeUrl = "https://crm.example.com/unsubscribe/abc",
        };

    [Fact]
    public async Task Send_Success_ReturnsTheMessageId_AndPostsASignedJsonRequest()
    {
        _handler.ResponseBody = "{\"MessageId\":\"ses-123\"}";

        var result = await Transport(Configured()).Send(Email());

        Assert.True(result.Succeeded);
        Assert.Equal("ses-123", result.ProviderMessageId);

        var seen = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Post, seen.Request.Method);
        Assert.Equal("https://email.us-east-1.amazonaws.com/v2/email/outbound-emails", seen.Request.RequestUri!.ToString());
        Assert.Equal("20260115T140000Z", seen.Request.Headers.GetValues("x-amz-date").Single());

        var authorization = seen.Request.Headers.GetValues("Authorization").Single();
        Assert.StartsWith("AWS4-HMAC-SHA256 Credential=AKIDTEST/20260115/us-east-1/ses/aws4_request, SignedHeaders=content-type;host;x-amz-date, Signature=", authorization);
        Assert.DoesNotContain("secret-key-value", authorization);
    }

    [Fact]
    public async Task Send_BuildsTheSesRequestBody()
    {
        _handler.ResponseBody = "{\"MessageId\":\"x\"}";

        await Transport(Configured(e => e.ConfigurationSetName = "crm-events")).Send(Email());

        using var json = JsonDocument.Parse(Assert.Single(_handler.Requests).Body);
        var root = json.RootElement;
        Assert.Equal("jobs@example.com", root.GetProperty("FromEmailAddress").GetString());
        Assert.Equal("pat@example.com", root.GetProperty("Destination").GetProperty("ToAddresses")[0].GetString());
        Assert.Equal("crm-events", root.GetProperty("ConfigurationSetName").GetString());

        var simple = root.GetProperty("Content").GetProperty("Simple");
        Assert.Equal("New roles", simple.GetProperty("Subject").GetProperty("Data").GetString());
        Assert.Contains("Unsubscribe:", simple.GetProperty("Body").GetProperty("Text").GetProperty("Data").GetString());

        var headers = simple.GetProperty("Headers");
        Assert.Equal("List-Unsubscribe", headers[0].GetProperty("Name").GetString());
        Assert.Equal("<https://crm.example.com/unsubscribe/abc>", headers[0].GetProperty("Value").GetString());
        Assert.Equal("List-Unsubscribe-Post", headers[1].GetProperty("Name").GetString());
    }

    [Fact]
    public async Task Send_WithATemporaryToken_SignsAndSendsIt_AndOmitsTheConfigurationSetWhenUnset()
    {
        _handler.ResponseBody = "{\"MessageId\":\"x\"}";

        await Transport(Configured(e => e.SessionToken = "tmp-token")).Send(Email());

        var seen = Assert.Single(_handler.Requests);
        Assert.Equal("tmp-token", seen.Request.Headers.GetValues("x-amz-security-token").Single());
        Assert.Contains("x-amz-security-token", seen.Request.Headers.GetValues("Authorization").Single());
        Assert.DoesNotContain("ConfigurationSetName", seen.Body);
    }

    [Fact]
    public async Task Send_NotConfigured_FailsWithoutAnyHttpCall()
    {
        var result = await Transport(new MessagingSettings()).Send(Email());

        Assert.False(result.Succeeded);
        Assert.Equal("NotConfigured", result.ErrorCode);
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public async Task Send_Rejected_UsesTheErrorTypeHeaderBeforeTheColon()
    {
        _handler.Status = HttpStatusCode.BadRequest;
        _handler.ResponseBody = "{\"message\":\"Email address is not verified.\"}";
        _handler.ResponseHeaders["x-amzn-ErrorType"] = "MessageRejected:http://internal.amazon.com/coral/com.amazonaws.sesv2/";

        var result = await Transport(Configured()).Send(Email());

        Assert.False(result.Succeeded);
        Assert.Equal("MessageRejected", result.ErrorCode);
        Assert.Equal("Email address is not verified.", result.ErrorMessage);
    }

    [Fact]
    public async Task Send_RejectedWithoutAHeader_FallsBackToTheHttpStatus()
    {
        _handler.Status = HttpStatusCode.Forbidden;
        _handler.ResponseBody = "not json";

        var result = await Transport(Configured()).Send(Email());

        Assert.Equal("Http403", result.ErrorCode);
    }

    [Fact]
    public async Task Send_NetworkFailure_IsAFailureNotAnException()
    {
        _handler.Throw = new HttpRequestException("boom");

        var result = await Transport(Configured()).Send(Email());

        Assert.False(result.Succeeded);
        Assert.Equal("Exception", result.ErrorCode);
    }

    [Fact]
    public async Task Send_EndpointOverride_ReplacesTheAwsHost()
    {
        _handler.ResponseBody = "{\"MessageId\":\"x\"}";

        await Transport(Configured(e => e.EndpointOverride = "http://localhost:4566/")).Send(Email());

        Assert.Equal("http://localhost:4566/v2/email/outbound-emails", Assert.Single(_handler.Requests).Request.RequestUri!.ToString());
    }
}
