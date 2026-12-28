using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Nullref.RecruiterCrm.WebsiteApi.Tests;

/// <summary>
/// The host itself: it builds and reaches its database, it refuses to start on a configuration that would be unsafe, and every response (even
/// an error) carries the security headers and the API's JSON error shape.
/// </summary>
public class StartupTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public StartupTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    /// <summary>The smoke test: the real <c>Startup</c> builds a host, and the data context in it can be reached and holds the seeded cast.</summary>
    [Fact]
    public async Task TheHostBuilds_AndTheDataContextIsReachable()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();

        Assert.True(await context.Database.CanConnectAsync());
        Assert.Equal(5, await context.AppUser.CountAsync());
        Assert.True(await context.Prospect.AnyAsync(x => x.Id == _factory.Cast.ProspectAId));
    }

    [Fact]
    public async Task AnUnknownPath_Is404()
    {
        var response = await _client.GetAsync("api/v1/no-such-resource");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AnUnauthenticatedResponse_CarriesTheSecurityHeaders()
    {
        var response = await _client.GetAsync("api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
    }

    /// <summary>A domain exception becomes the status the standard says, with the API's JSON error shape and the trace id.</summary>
    [Fact]
    public async Task ANotFound_IsJsonWithAStatusAndATraceId()
    {
        var login = await _client.PostAsJsonAsync("api/v1/auth/login", new { email = TestCast.AdminEmail, password = CustomWebApplicationFactory.TestPassword });
        using var token = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.RootElement.GetProperty("accessToken").GetString());

        var response = await _client.GetAsync($"api/v1/prospect/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(404, body.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("traceId").GetString()));
    }

    /// <summary>A forged or garbage token is a 401, not a 500.</summary>
    [Fact]
    public async Task AGarbageBearerToken_Is401()
    {
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not.a.token");

        var response = await _client.GetAsync("api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ------------------------------------------------------------------------------- configuration guards

    private static void ConfigureServices(Dictionary<string, string?> settings, string environment)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var env = new Mock<IWebHostEnvironment>();
        env.SetupGet(x => x.EnvironmentName).Returns(environment);

        new Startup(configuration, env.Object).ConfigureServices(new ServiceCollection());
    }

    private static Dictionary<string, string?> Valid() => new()
    {
        ["ConnectionStrings:Default"] = "Host=localhost;Database=crm",
        ["Jwt:Issuer"] = "issuer",
        ["Jwt:Audience"] = "audience",
        ["Jwt:SigningKey"] = new string('k', 32),
    };

    [Fact]
    public void AValidConfiguration_Starts()
    {
        var exception = Record.Exception(() => ConfigureServices(Valid(), Environments.Production));

        Assert.Null(exception);
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short")]
    public void AMissingOrShortSigningKey_RefusesToStart(string key)
    {
        var settings = Valid();
        settings["Jwt:SigningKey"] = key;

        var exception = Assert.Throws<InvalidOperationException>(() => ConfigureServices(settings, Environments.Production));

        Assert.Contains("Jwt:SigningKey", exception.Message);
    }

    [Theory]
    [InlineData("Jwt:Audience")]
    [InlineData("Jwt:Issuer")]
    public void AMissingIssuerOrAudience_RefusesToStart(string key)
    {
        var settings = Valid();
        settings[key] = "";

        var exception = Assert.Throws<InvalidOperationException>(() => ConfigureServices(settings, Environments.Production));

        Assert.Contains("Issuer", exception.Message);
    }

    /// <summary>Outside Development an empty connection string is an error, not a quiet in-memory database that forgets everything.</summary>
    [Fact]
    public void NoConnectionString_RefusesToStartOutsideDevelopment()
    {
        var settings = Valid();
        settings["ConnectionStrings:Default"] = "";

        var exception = Assert.Throws<InvalidOperationException>(() => ConfigureServices(settings, Environments.Production));
        Assert.Contains("ConnectionStrings:Default", exception.Message);

        Assert.Null(Record.Exception(() => ConfigureServices(settings, Environments.Development)));
    }
}
