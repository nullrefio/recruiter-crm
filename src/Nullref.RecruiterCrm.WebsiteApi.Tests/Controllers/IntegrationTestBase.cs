using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Nullref.RecruiterCrm.WebsiteApi.Tests.Controllers;

/// <summary>
/// Base class for controller integration tests: one <see cref="CustomWebApplicationFactory"/> (and so one seeded in-memory database) per
/// concrete test class, shared across that class's cases through <see cref="IClassFixture{TFixture}"/>.
/// </summary>
/// <remarks>
/// Signing in goes through the real login endpoint rather than minting a token in the test: it proves the whole chain (the login action,
/// the token it issues, the bearer scheme, the claim the middleware lifts onto <c>IUserContextService</c>, and the permission read from the
/// database), which is where the interesting mistakes live.
/// </remarks>
public abstract class IntegrationTestBase : IClassFixture<CustomWebApplicationFactory>
{
    internal const string BaseApiUrl = "api/v1/";

    /// <summary>A well-formed id that exists nowhere. Authorization is decided before any lookup, so it is enough to prove a 401/403.</summary>
    internal const string AnyId = "3f2c9a52-0000-4000-8000-000000000001";

    protected static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    protected readonly CustomWebApplicationFactory _factory;
    protected readonly HttpClient _client;
    protected readonly ITestOutputHelper _outputHelper;

    protected IntegrationTestBase(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
    {
        _factory = factory;
        _outputHelper = outputHelper;
        _client = factory.CreateClient();
    }

    /// <summary>The people and rows the factory seeded.</summary>
    protected TestCast Cast => _factory.Cast;

    /// <summary>Signs in as <paramref name="email"/> (any of <see cref="TestCast"/>'s) and attaches the bearer token to the client.</summary>
    protected async Task SignIn(string email)
    {
        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}auth/login", new
        {
            email,
            password = CustomWebApplicationFactory.TestPassword,
        });

        // A failure here is a broken fixture, not a failing assertion in the test that called it: say so plainly rather than letting
        // the caller fail on a missing token twenty lines later.
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Could not sign in as {email} ({(int)response.StatusCode}): {await response.Content.ReadAsStringAsync()}");
        }

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var token = body.RootElement.GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    protected Task SignInAsAdmin() => SignIn(TestCast.AdminEmail);
    protected Task SignInAsTeamLead() => SignIn(TestCast.TeamLeadEmail);
    protected Task SignInAsRecruiter() => SignIn(TestCast.RecruiterAEmail);
    protected Task SignInAsOtherTeamRecruiter() => SignIn(TestCast.RecruiterBEmail);
    protected Task SignInAsViewer() => SignIn(TestCast.ViewerEmail);

    /// <summary>Drops the bearer token, leaving the client anonymous.</summary>
    protected void SignOut() => _client.DefaultRequestHeaders.Authorization = null;

    /// <summary>
    /// Sends <paramref name="method"/> to <paramref name="path"/> (relative to the host, so <c>api/v1/...</c>) with a JSON body when the
    /// method carries one. A body is always sent for POST and PUT (an empty object when none is given) because an action that consumes JSON
    /// answers 415 to a request with no content type before authentication ever runs.
    /// </summary>
    protected Task<HttpResponseMessage> Send(string method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT" or "PATCH")
            request.Content = JsonContent.Create(body ?? new { });

        return _client.SendAsync(request);
    }

    protected static async Task<JsonDocument> ReadJson(HttpResponseMessage response)
        => JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    /// <summary>Fails with the response body in the message, which is what you want to see when an expected status is wrong.</summary>
    protected static async Task AssertStatus(HttpStatusCode expected, HttpResponseMessage response)
    {
        if (response.StatusCode != expected)
        {
            Assert.Fail($"Expected {(int)expected} {expected} but got {(int)response.StatusCode} {response.StatusCode}: " +
                        await response.Content.ReadAsStringAsync());
        }
    }

    /// <summary>The relative URL for a route below <c>api/v1/</c>.</summary>
    protected static string Url(string template) => BaseApiUrl + template;

    // ------------------------------------------------------------------------------- the controllers' real routes

    /// <summary>
    /// Every controller action's verb and route, with the version segment filled in as <c>1</c> and every other <c>{parameter}</c> replaced by
    /// <see cref="AnyId"/>, so it can be compared with the route constants in the tests.
    /// </summary>
    private IEnumerable<(string Controller, string Method, string Path)> ControllerRoutes()
    {
        var actions = _factory.Services.GetRequiredService<IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items.OfType<ControllerActionDescriptor>();

        foreach (var action in actions)
        {
            var template = action.AttributeRouteInfo?.Template;
            if (template is null)
                continue;

            var path = Regex.Replace(template.Replace("{version:apiVersion}", "1"), @"\{[^}]*\}", AnyId);
            var methods = action.ActionConstraints?.OfType<HttpMethodActionConstraint>().SelectMany(c => c.HttpMethods) ?? [];
            foreach (var method in methods)
                yield return (action.ControllerName, method, path);
        }
    }

    /// <summary>Fails unless <paramref name="method"/> <paramref name="path"/> is a route some controller actually serves.</summary>
    protected void AssertRouteExists(string method, string path)
        => Assert.True(
            ControllerRoutes().Any(r => r.Method == method && string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase)),
            $"No controller serves {method} {path}. Was the route renamed?");

    /// <summary>Fails unless the controller has exactly <paramref name="expected"/> actions, the number the test class lists.</summary>
    protected void AssertEveryRouteOf(string controllerName, int expected)
        => Assert.Equal(expected, ControllerRoutes().Count(r => r.Controller == controllerName));
}
