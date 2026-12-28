namespace Nullref.RecruiterCrm.WebsiteApi.Tests.Controllers;

/// <summary>
/// <c>AuthController</c>: every route answers 401 to an anonymous caller, and the permission gate refuses the roles that lack the permission and lets the roles that hold it through.
/// </summary>
/// <remarks>
/// The gate rows are generated from the controller attributes and the role table in <c>RolePermissions</c> (a change to either is a change to who can do what, and this file should change with it). A route that takes a body or a required query value is left out of the gate rows: an invalid model is a 400 before the permission filter runs, so a 403 could not be asserted without a valid body.
/// A role that holds the permission is asserted only to get past the gate (not 401, not 403, not a 5xx): the ids here do not exist, so 404 is the expected answer.
/// </remarks>
public class AuthControllerIT : IntegrationTestBase
{
    internal const string ExecuteLoginRoute = BaseApiUrl + "auth/login";
    internal const string GetMeRoute = BaseApiUrl + "auth/me";
    internal const string UpdateNoReturnPasswordRoute = BaseApiUrl + "auth/password";

    public AuthControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    public static TheoryData<string, string> AllRoutes => new()
    {
        { "POST", ExecuteLoginRoute },
        { "GET", GetMeRoute },
        { "PUT", UpdateNoReturnPasswordRoute },
    };

    /// <summary>The route constants in this file are real routes: renaming one in the controller fails here, not silently in the website.</summary>
    [Theory]
    [MemberData(nameof(AllRoutes))]
    public void TheRoute_IsOneOfTheControllersRoutes(string method, string path)
        => AssertRouteExists(method, path);

    /// <summary>A new action on the controller has to be added to this file (and so get its 401 and gate tests).</summary>
    [Fact]
    public void EveryRouteOfTheController_IsListedHere()
        => AssertEveryRouteOf("Auth", 3);

    public static TheoryData<string, string> AuthenticatedRoutes => new()
    {
        { "GET", GetMeRoute },
        { "PUT", UpdateNoReturnPasswordRoute },
    };

    [Theory]
    [MemberData(nameof(AuthenticatedRoutes))]
    public async Task Endpoints_Are401ForAnAnonymousCaller(string method, string path)
    {
        SignOut();

        var response = await Send(method, path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    public static TheoryData<string, string, string> PermittedRoutes => new()
    {
        { TestCast.RecruiterAEmail, "GET", GetMeRoute },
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

    private const string Wrong = "Wrong-password-1";

    [Fact]
    public async Task Login_WithTheRightDetails_ReturnsATokenForThatUser()
    {
        var response = await Send("POST", ExecuteLoginRoute, new { email = TestCast.RecruiterAEmail, password = CustomWebApplicationFactory.TestPassword });

        await AssertStatus(HttpStatusCode.OK, response);
        using var body = await ReadJson(response);
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("accessToken").GetString()));
        Assert.Equal("Recruiter", body.RootElement.GetProperty("role").GetString());
        Assert.Equal(Cast.RecruiterAId, body.RootElement.GetProperty("userId").GetGuid());
    }

    [Theory]
    [InlineData(TestCast.RecruiterAEmail, Wrong)]
    [InlineData("nobody@example.com", CustomWebApplicationFactory.TestPassword)]
    public async Task Login_WithAWrongDetail_Is401WhicheverPartWasWrong(string email, string password)
    {
        var response = await Send("POST", ExecuteLoginRoute, new { email, password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>An annotation failure is a 400 from <c>[ApiController]</c>; validation raised inside a service is a 422 (standards section 17).</summary>
    [Fact]
    public async Task Login_WithNothing_Is400()
    {
        var response = await Send("POST", ExecuteLoginRoute, new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Me_ReportsTheSeatAndThePermissionsOfTheRole()
    {
        await SignInAsTeamLead();

        var response = await _client.GetAsync(GetMeRoute);

        await AssertStatus(HttpStatusCode.OK, response);
        using var body = await ReadJson(response);
        Assert.Equal(TestCast.TeamLeadEmail, body.RootElement.GetProperty("email").GetString());
        Assert.Equal("TeamLead", body.RootElement.GetProperty("role").GetString());
        var permissions = body.RootElement.GetProperty("permissions").EnumerateArray().Select(x => x.GetString()).ToArray();
        Assert.Contains("ViewTeamProspects", permissions);
        Assert.DoesNotContain("ManageUsers", permissions);
    }

    [Fact]
    public async Task ChangePassword_WithTheWrongCurrentPassword_Is422AndNamesTheField()
    {
        await SignInAsRecruiter();

        var response = await Send("PUT", UpdateNoReturnPasswordRoute, new { currentPassword = Wrong, newPassword = "Another-password-2" });

        await AssertStatus(HttpStatusCode.UnprocessableEntity, response);
        using var body = await ReadJson(response);
        Assert.Contains(body.RootElement.GetProperty("errors").EnumerateObject(),
            p => string.Equals(p.Name, "currentPassword", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ChangePassword_ToOneBelowThePolicy_Is400()
    {
        await SignInAsRecruiter();

        var response = await Send("PUT", UpdateNoReturnPasswordRoute, new { currentPassword = CustomWebApplicationFactory.TestPassword, newPassword = "short" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>The only test that changes a password, and it uses the viewer, whom no other test in this class signs in as.</summary>
    [Fact]
    public async Task ChangePassword_ThenOnlyTheNewPasswordSignsIn()
    {
        const string newPassword = "Another-password-2";
        await SignInAsViewer();

        var change = await Send("PUT", UpdateNoReturnPasswordRoute, new { currentPassword = CustomWebApplicationFactory.TestPassword, newPassword });
        await AssertStatus(HttpStatusCode.NoContent, change);

        SignOut();
        var old = await Send("POST", ExecuteLoginRoute, new { email = TestCast.ViewerEmail, password = CustomWebApplicationFactory.TestPassword });
        var fresh = await Send("POST", ExecuteLoginRoute, new { email = TestCast.ViewerEmail, password = newPassword });

        Assert.Equal(HttpStatusCode.Unauthorized, old.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
    }

}
