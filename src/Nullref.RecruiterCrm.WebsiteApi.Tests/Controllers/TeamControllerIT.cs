namespace Nullref.RecruiterCrm.WebsiteApi.Tests.Controllers;

/// <summary>
/// <c>TeamController</c>: the one route answers 401 to an anonymous caller, every signed-in role gets past the permission gate, and an admin
/// sees every team while anyone else sees only their own.
/// </summary>
/// <remarks>
/// A role that holds the permission is asserted only to get past the gate (not 401, not 403, not a 5xx).
/// </remarks>
public class TeamControllerIT : IntegrationTestBase
{
    internal const string GetRoute = BaseApiUrl + "team";

    public TeamControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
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
        => AssertEveryRouteOf("Team", 1);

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

    private async Task<Guid[]> VisibleTeamIds()
    {
        var response = await _client.GetAsync(GetRoute);
        await AssertStatus(HttpStatusCode.OK, response);
        using var body = await ReadJson(response);
        return body.RootElement.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("teamId").GetGuid()).ToArray();
    }

    [Fact]
    public async Task List_ShowsEachCallerOnlyTheTeamsTheirRoleMaySee()
    {
        await SignInAsRecruiter();
        Assert.Equal(new[] { Cast.TeamAId }, await VisibleTeamIds());

        await SignInAsOtherTeamRecruiter();
        Assert.Equal(new[] { Cast.TeamBId }, await VisibleTeamIds());

        await SignInAsAdmin();
        var admin = await VisibleTeamIds();
        Assert.Contains(Cast.TeamAId, admin);
        Assert.Contains(Cast.TeamBId, admin);
    }

    [Fact]
    public async Task List_Row_CarriesNameAndMemberCount()
    {
        await SignInAsAdmin();

        var response = await _client.GetAsync(GetRoute);

        await AssertStatus(HttpStatusCode.OK, response);
        using var body = await ReadJson(response);
        var teamA = body.RootElement.GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("teamId").GetGuid() == Cast.TeamAId);
        Assert.Equal("Team A", teamA.GetProperty("name").GetString());
        Assert.True(teamA.GetProperty("memberCount").GetInt32() >= 3);
        Assert.True(teamA.GetProperty("isActive").GetBoolean());
    }
}
