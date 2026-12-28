namespace Nullref.RecruiterCrm.WebsiteApi.Tests.Controllers;

/// <summary>
/// <c>SuppressionController</c>: every route answers 401 to an anonymous caller, and the permission gate refuses the roles that lack the permission and lets the roles that hold it through.
/// </summary>
/// <remarks>
/// The gate rows are generated from the controller attributes and the role table in <c>RolePermissions</c> (a change to either is a change to who can do what, and this file should change with it). A route that takes a body or a required query value is left out of the gate rows: an invalid model is a 400 before the permission filter runs, so a 403 could not be asserted without a valid body.
/// A role that holds the permission is asserted only to get past the gate (not 401, not 403, not a 5xx): the ids here do not exist, so 404 is the expected answer.
/// </remarks>
public class SuppressionControllerIT : IntegrationTestBase
{
    internal const string GetRoute = BaseApiUrl + "suppression";
    internal const string CreateRoute = BaseApiUrl + "suppression";
    internal const string DeleteRoute = BaseApiUrl + "suppression/" + AnyId;

    public SuppressionControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    public static TheoryData<string, string> AllRoutes => new()
    {
        { "GET", GetRoute },
        { "POST", CreateRoute },
        { "DELETE", DeleteRoute },
    };

    /// <summary>The route constants in this file are real routes: renaming one in the controller fails here, not silently in the website.</summary>
    [Theory]
    [MemberData(nameof(AllRoutes))]
    public void TheRoute_IsOneOfTheControllersRoutes(string method, string path)
        => AssertRouteExists(method, path);

    /// <summary>A new action on the controller has to be added to this file (and so get its 401 and gate tests).</summary>
    [Fact]
    public void EveryRouteOfTheController_IsListedHere()
        => AssertEveryRouteOf("Suppression", 3);

    public static TheoryData<string, string> AuthenticatedRoutes => new()
    {
        { "GET", GetRoute },
        { "POST", CreateRoute },
        { "DELETE", DeleteRoute },
    };

    [Theory]
    [MemberData(nameof(AuthenticatedRoutes))]
    public async Task Endpoints_Are401ForAnAnonymousCaller(string method, string path)
    {
        SignOut();

        var response = await Send(method, path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    public static TheoryData<string, string, string> RefusedRoutes => new()
    {
        { TestCast.ViewerEmail, "GET", GetRoute },
        { TestCast.RecruiterAEmail, "GET", GetRoute },
        { TestCast.TeamLeadEmail, "GET", GetRoute },
        { TestCast.ViewerEmail, "DELETE", DeleteRoute },
        { TestCast.RecruiterAEmail, "DELETE", DeleteRoute },
        { TestCast.TeamLeadEmail, "DELETE", DeleteRoute },
    };

    [Theory]
    [MemberData(nameof(RefusedRoutes))]
    public async Task TheGate_RefusesARoleWithoutThePermission(string email, string method, string path)
    {
        await SignIn(email);

        var response = await Send(method, path);

        await AssertStatus(HttpStatusCode.Forbidden, response);
    }

    public static TheoryData<string, string, string> PermittedRoutes => new()
    {
        { TestCast.AdminEmail, "GET", GetRoute },
        { TestCast.AdminEmail, "DELETE", DeleteRoute },
    };

    [Theory]
    [MemberData(nameof(PermittedRoutes))]
    public async Task TheGate_LetsARoleWithThePermissionThrough(string email, string method, string path)
    {
        await SignIn(email);

        var response = await Send(method, path);

        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.True((int)response.StatusCode < 500, $"{method} {path} as {email} gave {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    [Fact]
    public async Task Create_ListAndDelete_RoundTrip()
    {
        await SignInAsAdmin();

        var created = await Send("POST", CreateRoute, new { type = "Email", value = "block.me@example.com", reason = "Manual" });
        await AssertStatus(HttpStatusCode.Created, created);
        using var createdBody = await ReadJson(created);
        var id = createdBody.RootElement.GetProperty("suppressionId").GetGuid();

        var list = await _client.GetAsync(GetRoute);
        await AssertStatus(HttpStatusCode.OK, list);
        Assert.Contains("block.me@example.com", await list.Content.ReadAsStringAsync());

        var delete = await Send("DELETE", $"{BaseApiUrl}suppression/{id}");
        await AssertStatus(HttpStatusCode.NoContent, delete);
    }

    [Fact]
    public async Task Create_AsARecruiter_Is403_EvenWithAValidBody()
    {
        await SignInAsRecruiter();

        var response = await Send("POST", CreateRoute, new { type = "Email", value = "recruiter.try@example.com", reason = "Manual" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

}
