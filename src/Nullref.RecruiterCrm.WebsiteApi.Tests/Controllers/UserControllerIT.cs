namespace Nullref.RecruiterCrm.WebsiteApi.Tests.Controllers;

/// <summary>
/// <c>UserController</c>: the one route answers 401 to an anonymous caller, every signed-in role gets past the permission gate, and the
/// service's scope (an admin sees everyone, anyone else sees themselves and their own team) holds through the whole pipeline.
/// </summary>
/// <remarks>
/// A role that holds the permission is asserted only to get past the gate (not 401, not 403, not a 5xx).
/// </remarks>
public class UserControllerIT : IntegrationTestBase
{
    internal const string GetRoute = BaseApiUrl + "user";

    public UserControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    public static TheoryData<string, string> AllRoutes => new()
    {
        { "GET", GetRoute },
    };

    /// <summary>The route constants in this file are real routes: renaming one in the controller fails here, not silently in the website.</summary>
    [Theory]
    [MemberData(nameof(AllRoutes))]
    public void TheRoute_IsOneOfTheControllersRoutes(string method, string path)
        => AssertRouteExists(method, path);

    /// <summary>A new action on the controller has to be added to this file (and so get its 401 and gate tests).</summary>
    [Fact]
    public void EveryRouteOfTheController_IsListedHere()
        => AssertEveryRouteOf("User", 1);

    public static TheoryData<string, string> AuthenticatedRoutes => new()
    {
        { "GET", GetRoute },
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
        { TestCast.ViewerEmail, "GET", GetRoute },
        { TestCast.RecruiterAEmail, "GET", GetRoute },
        { TestCast.TeamLeadEmail, "GET", GetRoute },
        { TestCast.AdminEmail, "GET", GetRoute },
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

    private async Task<string[]> VisibleEmails()
    {
        var response = await _client.GetAsync(GetRoute);
        await AssertStatus(HttpStatusCode.OK, response);
        using var body = await ReadJson(response);
        return body.RootElement.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("email").GetString()!).OrderBy(x => x).ToArray();
    }

    [Fact]
    public async Task List_ShowsEachCallerOnlyWhoTheirRoleMaySee()
    {
        await SignInAsRecruiter();
        var recruiter = await VisibleEmails();
        Assert.Contains(TestCast.RecruiterAEmail, recruiter);
        Assert.Contains(TestCast.TeamLeadEmail, recruiter);
        Assert.DoesNotContain(TestCast.RecruiterBEmail, recruiter);
        Assert.DoesNotContain(TestCast.AdminEmail, recruiter);

        await SignInAsOtherTeamRecruiter();
        var otherTeam = await VisibleEmails();
        Assert.Equal(new[] { TestCast.RecruiterBEmail }, otherTeam);

        await SignInAsAdmin();
        var admin = await VisibleEmails();
        Assert.Contains(TestCast.RecruiterAEmail, admin);
        Assert.Contains(TestCast.RecruiterBEmail, admin);
        Assert.Contains(TestCast.AdminEmail, admin);
    }

    [Fact]
    public async Task List_NeverReturnsAPasswordHashOrAnyPasswordField()
    {
        await SignInAsAdmin();

        var response = await _client.GetAsync(GetRoute);

        await AssertStatus(HttpStatusCode.OK, response);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", text, StringComparison.OrdinalIgnoreCase);
        using var body = await ReadJson(response);
        Assert.NotEmpty(body.RootElement.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task List_Row_CarriesIdNameRoleTeamAndActiveFlag()
    {
        await SignInAsRecruiter();

        var response = await _client.GetAsync(GetRoute);

        await AssertStatus(HttpStatusCode.OK, response);
        using var body = await ReadJson(response);
        var lead = body.RootElement.GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("userId").GetGuid() == Cast.TeamLeadId);
        Assert.Equal("TeamLead", lead.GetProperty("role").GetString());
        Assert.Equal("Team A", lead.GetProperty("teamName").GetString());
        Assert.Equal(Cast.TeamAId, lead.GetProperty("teamId").GetGuid());
        Assert.True(lead.GetProperty("isActive").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(lead.GetProperty("firstName").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(lead.GetProperty("lastName").GetString()));
    }
}
