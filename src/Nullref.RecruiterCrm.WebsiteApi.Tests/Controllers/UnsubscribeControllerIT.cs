using Nullref.RecruiterCrm.Infrastructure;

namespace Nullref.RecruiterCrm.WebsiteApi.Tests.Controllers;

/// <summary>
/// <c>/unsubscribe/{token}</c>: the link in every email. Anonymous, outside <c>/api</c>, rate-limited, and the same 200 for a good, a bad and a
/// repeated token. GET never changes anything; POST (the button, and the RFC 8058 one-click post) does.
/// </summary>
public class UnsubscribeControllerIT : IntegrationTestBase
{
    internal const string UnsubscribePath = "unsubscribe/";

    public UnsubscribeControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public void TheRoute_IsOneOfTheControllersRoutes(string method)
        => AssertRouteExists(method, UnsubscribePath + AnyId);

    [Fact]
    public void EveryRouteOfTheController_IsListedHere()
        => AssertEveryRouteOf("Unsubscribe", 2);

    private string GoodToken() => UnsubscribeToken.Create(CustomWebApplicationFactory.UnsubscribeSigningKey, Cast.EmailContactPointAId);

    private static HttpContent OneClickForm()
        => new FormUrlEncodedContent([new KeyValuePair<string, string>("List-Unsubscribe", "One-Click")]);

    private async Task<bool> EmailIsSuppressed(string email = TestCast.ProspectAEmail)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();
        return await context.Suppression.AsNoTracking()
            .AnyAsync(x => x.Type == ContactPointTypeConstants.Email && x.NormalizedValue == email);
    }

    [Fact]
    public async Task Get_IsReachableWithoutAToken_AndChangesNothing()
    {
        SignOut();
        // The POST tests suppress the first address, and tests in a class run in no promised order, so this one uses the second address,
        // which nothing else touches.
        var token = UnsubscribeToken.Create(CustomWebApplicationFactory.UnsubscribeSigningKey, Cast.SecondEmailContactPointAId);

        var response = await _client.GetAsync(UnsubscribePath + token);

        await AssertStatus(HttpStatusCode.OK, response);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("<form", await response.Content.ReadAsStringAsync());
        Assert.False(await EmailIsSuppressed(TestCast.ProspectASecondEmail));
    }

    [Fact]
    public async Task Get_ForABadToken_Is200AndLooksTheSameAsAGoodOne()
    {
        var good = await (await _client.GetAsync(UnsubscribePath + GoodToken())).Content.ReadAsStringAsync();
        var bad = await _client.GetAsync(UnsubscribePath + "not-a-token");

        await AssertStatus(HttpStatusCode.OK, bad);
        // The page shows the same sentence and a form for either; only the form's action (which holds the token) differs.
        var badBody = await bad.Content.ReadAsStringAsync();
        Assert.Equal(Strip(good), Strip(badBody));

        static string Strip(string html) => System.Text.RegularExpressions.Regex.Replace(html, "action=\"[^\"]*\"", "action=\"\"");
    }

    [Fact]
    public async Task Post_WithAGoodToken_UnsubscribesTheAddress_AndNeedsNoTokenOrCookie()
    {
        SignOut();

        var response = await _client.PostAsync(UnsubscribePath + GoodToken(), OneClickForm());

        await AssertStatus(HttpStatusCode.OK, response);
        Assert.True(await EmailIsSuppressed());
    }

    [Fact]
    public async Task Post_ForABadOrRepeatedToken_IsTheSame200()
    {
        var bad = await _client.PostAsync(UnsubscribePath + "not-a-token", OneClickForm());
        var first = await _client.PostAsync(UnsubscribePath + GoodToken(), OneClickForm());
        var again = await _client.PostAsync(UnsubscribePath + GoodToken(), OneClickForm());

        Assert.Equal(HttpStatusCode.OK, bad.StatusCode);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await again.Content.ReadAsStringAsync());
        Assert.Equal(await first.Content.ReadAsStringAsync(), await bad.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ThePage_IsNotFramable_AndDoesNotLeakTheTokenInTheReferer()
    {
        var response = await _client.GetAsync(UnsubscribePath + GoodToken());

        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task TheUnsubscribeRoute_IsNotInTheOpenApiDocument()
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync("api/swagger/v1/swagger.json"));

        Assert.DoesNotContain(
            document.RootElement.GetProperty("paths").EnumerateObject(),
            p => p.Name.Contains("unsubscribe", StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>The unsubscribe rate limit, lowered to three a minute here (30 by default): the fourth request from one address is a 429.</summary>
public class UnsubscribeRateLimitIT : IClassFixture<UnsubscribeRateLimitIT.LowLimitFactory>
{
    private readonly HttpClient _client;

    public UnsubscribeRateLimitIT(LowLimitFactory factory)
    {
        _client = factory.CreateClient();
    }

    public sealed class LowLimitFactory : CustomWebApplicationFactory
    {
        protected override IReadOnlyDictionary<string, string?> ExtraSettings { get; } = new Dictionary<string, string?>
        {
            ["Messaging:UnsubscribeRateLimitPerMinute"] = "3",
        };
    }

    [Fact]
    public async Task TheUnsubscribeRoute_IsRateLimited()
    {
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
            statuses.Add((await _client.GetAsync("unsubscribe/not-a-token")).StatusCode);

        Assert.Equal(
            new[] { HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests },
            statuses.ToArray());
    }
}
