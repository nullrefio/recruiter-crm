using System.Text;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.WebsiteApi.Tests.Controllers;

/// <summary>
/// The provider webhooks: anonymous, signature-verified, answering a status code and (for Twilio) an empty TwiML document, nothing else.
/// </summary>
/// <remarks>
/// <para>
/// These are deliberate exceptions to the controller rules (no <c>[HasPermission]</c>, no parameters, anonymous): the caller is Twilio or
/// Amazon, not a user, and the credential is the provider's signature. So the tests that matter here are that the route is reachable with
/// no bearer token, that a request that does not verify is a bare 403, and that a request that does verify is acted on.
/// </para>
/// <para>
/// Signatures are computed with the production <c>TwilioSignatureVerifier.Compute</c>, the same code the service verifies with, so a bug common to both
/// would not show here. The provider-side algorithm itself is covered in <c>Integrations.Messaging.Tests</c>. A request SNS really signed is not
/// reproduced here, so the accepted-SES path is covered by the service tests only; this class proves the rejection and the wiring.
/// </para>
/// </remarks>
public class WebhookControllerIT : IntegrationTestBase
{
    internal const string TwilioInboundRoute = BaseApiUrl + "webhook/twilio/inbound";
    internal const string TwilioStatusRoute = BaseApiUrl + "webhook/twilio/status";
    internal const string SesRoute = BaseApiUrl + "webhook/ses";

    public WebhookControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    public static TheoryData<string, string> AllRoutes => new()
    {
        { "POST", TwilioInboundRoute },
        { "POST", TwilioStatusRoute },
        { "POST", SesRoute },
    };

    [Theory]
    [MemberData(nameof(AllRoutes))]
    public void TheRoute_IsOneOfTheControllersRoutes(string method, string path)
        => AssertRouteExists(method, path);

    [Fact]
    public void EveryRouteOfTheController_IsListedHere()
        => AssertEveryRouteOf("Webhook", 3);

    private static string Sign(string url, IReadOnlyList<KeyValuePair<string, string>> fields)
        => TwilioSignatureVerifier.Compute(CustomWebApplicationFactory.TwilioAuthToken, url, fields);

    private Task<HttpResponseMessage> PostForm(string route, IReadOnlyList<KeyValuePair<string, string>> fields, string? signature)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, route) { Content = new FormUrlEncodedContent(fields) };
        if (signature is not null)
            request.Headers.Add(TwilioSignatureVerifier.HeaderName, signature);

        return _client.SendAsync(request);
    }

    private static List<KeyValuePair<string, string>> Text(string from, string body, string sid)
        =>
        [
            new("MessageSid", sid),
            new("From", from),
            new("To", "+14045550100"),
            new("Body", body),
        ];

    private async Task<bool> PhoneIsSuppressed(string phone)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();
        return await context.Suppression.AsNoTracking()
            .AnyAsync(x => x.Type == ContactPointTypeConstants.Phone && x.NormalizedValue == phone);
    }

    [Fact]
    public async Task TwilioInbound_IsReachableWithoutAToken_AndAnswersEmptyTwiML()
    {
        SignOut();
        var fields = Text("+15005550006", "Hello, is this still open?", "SM-it-unknown-sender");

        var response = await PostForm(TwilioInboundRoute, fields, Sign(CustomWebApplicationFactory.TwilioInboundUrl, fields));

        await AssertStatus(HttpStatusCode.OK, response);
        Assert.Equal("text/xml", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("<Response/>", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TwilioInbound_WithABadSignature_Is403WithNoBody()
    {
        var fields = Text("+15005550006", "Hello", "SM-it-bad-signature");

        var response = await PostForm(TwilioInboundRoute, fields, "not-the-signature");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TwilioInbound_WithNoSignatureHeader_Is403WithNoBody()
    {
        var fields = Text("+15005550006", "Hello", "SM-it-no-signature");

        var response = await PostForm(TwilioInboundRoute, fields, signature: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
    }

    /// <summary>A signature is for one URL. The status callback's signature must not open the inbound endpoint.</summary>
    [Fact]
    public async Task TwilioInbound_SignedForTheStatusUrl_Is403()
    {
        var fields = Text("+15005550006", "Hello", "SM-it-wrong-url");

        var response = await PostForm(TwilioInboundRoute, fields, Sign(CustomWebApplicationFactory.TwilioStatusUrl, fields));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>The signature covers the fields, so changing one after signing must fail.</summary>
    [Fact]
    public async Task TwilioInbound_WithAFieldChangedAfterSigning_Is403()
    {
        var fields = Text("+15005550006", "Hello", "SM-it-tampered");
        var signature = Sign(CustomWebApplicationFactory.TwilioInboundUrl, fields);
        fields[3] = new KeyValuePair<string, string>("Body", "Hello, but changed");

        var response = await PostForm(TwilioInboundRoute, fields, signature);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>The end-to-end one: a verified STOP from a number with text consent suppresses that number.</summary>
    [Fact]
    public async Task TwilioInbound_AVerifiedStop_OptsTheNumberOut()
    {
        Assert.False(await PhoneIsSuppressed(TestCast.ProspectAPhone));
        var fields = Text(TestCast.ProspectAPhone, "STOP", "SM-it-stop");

        var response = await PostForm(TwilioInboundRoute, fields, Sign(CustomWebApplicationFactory.TwilioInboundUrl, fields));

        await AssertStatus(HttpStatusCode.OK, response);
        Assert.True(await PhoneIsSuppressed(TestCast.ProspectAPhone));
    }

    [Fact]
    public async Task TwilioStatus_IsReachableWithoutAToken_AndAnswersEmptyTwiML()
    {
        SignOut();
        var fields = new List<KeyValuePair<string, string>> { new("MessageSid", "SM-it-no-such-message"), new("MessageStatus", "delivered") };

        var response = await PostForm(TwilioStatusRoute, fields, Sign(CustomWebApplicationFactory.TwilioStatusUrl, fields));

        await AssertStatus(HttpStatusCode.OK, response);
        Assert.Equal("<Response/>", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TwilioStatus_WithABadSignature_Is403WithNoBody()
    {
        var fields = new List<KeyValuePair<string, string>> { new("MessageSid", "SM-it-x"), new("MessageStatus", "delivered") };

        var response = await PostForm(TwilioStatusRoute, fields, "not-the-signature");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
    }

    /// <summary>The Twilio endpoints consume a form. Anything else is refused by the framework before the action runs.</summary>
    [Fact]
    public async Task TwilioInbound_WithAJsonBody_Is415()
    {
        var response = await Send("POST", TwilioInboundRoute, new { from = "+15005550006", body = "hi" });

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Ses_IsReachableWithoutAToken_AndRefusesAnUnverifiedBody()
    {
        SignOut();
        var content = new StringContent("{\"Type\":\"Notification\",\"Message\":\"{}\"}", Encoding.UTF8, "text/plain");

        var response = await _client.PostAsync(SesRoute, content);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ses_WithAnEmptyBody_IsRefusedWithNoBody()
    {
        var response = await _client.PostAsync(SesRoute, new StringContent(string.Empty, Encoding.UTF8, "text/plain"));

        // The model requires a body, so this is refused as invalid input before there is a signature to check.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
    }

    /// <summary>The webhooks are not part of the website's contract, so Swagger does not list them.</summary>
    [Theory]
    [InlineData("/api/v1/webhook/twilio/inbound")]
    [InlineData("/api/v1/webhook/twilio/status")]
    [InlineData("/api/v1/webhook/ses")]
    public async Task TheWebhooks_AreNotInTheOpenApiDocument(string path)
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync("api/swagger/v1/swagger.json"));

        Assert.False(document.RootElement.GetProperty("paths").TryGetProperty(path, out _), $"{path} must stay out of the public contract.");
    }
}

/// <summary>
/// The webhook rate limit: the fourth request in a minute from one address is a 429, signed or not. The limit is lowered to three here and
/// is 120 a minute by default.
/// </summary>
public class WebhookRateLimitIT : IClassFixture<WebhookRateLimitIT.LowLimitFactory>
{
    private readonly HttpClient _client;

    public WebhookRateLimitIT(LowLimitFactory factory)
    {
        _client = factory.CreateClient();
    }

    public sealed class LowLimitFactory : CustomWebApplicationFactory
    {
        protected override IReadOnlyDictionary<string, string?> ExtraSettings { get; } = new Dictionary<string, string?>
        {
            ["Messaging:WebhookRateLimitPerMinute"] = "3",
        };
    }

    [Fact]
    public async Task TheWebhooks_AreRateLimited()
    {
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
        {
            var response = await _client.PostAsync(
                WebhookControllerIT.TwilioInboundRoute,
                new FormUrlEncodedContent([new KeyValuePair<string, string>("MessageSid", "SM-it-flood")]));
            statuses.Add(response.StatusCode);
        }

        // Each unsigned post is a 403 until the limit, then a 429.
        Assert.Equal(
            new[] { HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests },
            statuses.ToArray());
    }
}
