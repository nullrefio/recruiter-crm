namespace Nullref.RecruiterCrm.WebsiteApi.Tests.Controllers;

/// <summary>
/// <c>ProspectController</c>: every route answers 401 to an anonymous caller, and the permission gate refuses the roles that lack the permission and lets the roles that hold it through.
/// </summary>
/// <remarks>
/// The gate rows are generated from the controller attributes and the role table in <c>RolePermissions</c> (a change to either is a change to who can do what, and this file should change with it). A route that takes a body or a required query value is left out of the gate rows: an invalid model is a 400 before the permission filter runs, so a 403 could not be asserted without a valid body.
/// A role that holds the permission is asserted only to get past the gate (not 401, not 403, not a 5xx): the ids here do not exist, so 404 is the expected answer.
/// </remarks>
public class ProspectControllerIT : IntegrationTestBase
{
    internal const string GetRoute = BaseApiUrl + "prospect";
    internal const string GetProspectRoute = BaseApiUrl + "prospect/" + AnyId;
    internal const string CreateRoute = BaseApiUrl + "prospect";
    internal const string UpdateRoute = BaseApiUrl + "prospect/" + AnyId;
    internal const string UpdateStageRoute = BaseApiUrl + "prospect/" + AnyId + "/stage";
    internal const string UpdateOwnerRoute = BaseApiUrl + "prospect/" + AnyId + "/owner";
    internal const string GetContactabilityRoute = BaseApiUrl + "prospect/" + AnyId + "/contactability";

    public ProspectControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    public static TheoryData<string, string> AllRoutes => new()
    {
        { "GET", GetRoute },
        { "GET", GetProspectRoute },
        { "POST", CreateRoute },
        { "PUT", UpdateRoute },
        { "PUT", UpdateStageRoute },
        { "PUT", UpdateOwnerRoute },
        { "GET", GetContactabilityRoute },
    };

    /// <summary>The route constants in this file are real routes: renaming one in the controller fails here, not silently in the website.</summary>
    [Theory]
    [MemberData(nameof(AllRoutes))]
    public void TheRoute_IsOneOfTheControllersRoutes(string method, string path)
        => AssertRouteExists(method, path);

    /// <summary>A new action on the controller has to be added to this file (and so get its 401 and gate tests).</summary>
    [Fact]
    public void EveryRouteOfTheController_IsListedHere()
        => AssertEveryRouteOf("Prospect", 7);

    public static TheoryData<string, string> AuthenticatedRoutes => new()
    {
        { "GET", GetRoute },
        { "GET", GetProspectRoute },
        { "POST", CreateRoute },
        { "PUT", UpdateRoute },
        { "PUT", UpdateStageRoute },
        { "PUT", UpdateOwnerRoute },
        { "GET", GetContactabilityRoute },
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
        { TestCast.AdminEmail, "GET", GetRoute },
        { TestCast.ViewerEmail, "GET", GetProspectRoute },
        { TestCast.AdminEmail, "GET", GetProspectRoute },
        { TestCast.ViewerEmail, "GET", GetContactabilityRoute },
        { TestCast.AdminEmail, "GET", GetContactabilityRoute },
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

    private string ProspectUrl(Guid id) => $"{BaseApiUrl}prospect/{id}";

    private async Task<string[]> VisibleLastNames()
    {
        var response = await _client.GetAsync(GetRoute);
        await AssertStatus(HttpStatusCode.OK, response);
        using var body = await ReadJson(response);
        return body.RootElement.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("lastName").GetString()!).ToArray();
    }

    /// <summary>The row scope is decided in the service from the role's view permission; this proves it holds through the whole pipeline.</summary>
    [Fact]
    public async Task List_ShowsEachCallerOnlyWhatTheirRoleMaySee()
    {
        await SignInAsRecruiter();
        var recruiter = await VisibleLastNames();
        Assert.Contains("ProspectA", recruiter);
        Assert.DoesNotContain("ProspectB", recruiter);

        await SignInAsOtherTeamRecruiter();
        var otherTeam = await VisibleLastNames();
        Assert.Contains("ProspectB", otherTeam);
        Assert.DoesNotContain("ProspectA", otherTeam);

        await SignInAsTeamLead();
        var lead = await VisibleLastNames();
        Assert.Contains("ProspectA", lead);
        Assert.DoesNotContain("ProspectB", lead);

        await SignInAsAdmin();
        var admin = await VisibleLastNames();
        Assert.Contains("ProspectA", admin);
        Assert.Contains("ProspectB", admin);
    }

    [Fact]
    public async Task Get_AProspectInScope_Is200()
    {
        await SignInAsRecruiter();

        var response = await _client.GetAsync(ProspectUrl(Cast.ProspectAId));

        await AssertStatus(HttpStatusCode.OK, response);
        using var body = await ReadJson(response);
        Assert.Equal(Cast.ProspectAId, body.RootElement.GetProperty("prospectId").GetGuid());
    }

    /// <summary>Outside the caller's scope is a 404, the same answer as for an id that does not exist, so ids are not an oracle.</summary>
    [Fact]
    public async Task Get_AProspectOutsideTheScope_Is404NotForbidden()
    {
        await SignInAsOtherTeamRecruiter();

        var outside = await _client.GetAsync(ProspectUrl(Cast.ProspectAId));
        var missing = await _client.GetAsync(ProspectUrl(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, outside.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Create_Is201_AndTheProspectCanBeReadBack()
    {
        await SignInAsRecruiter();

        var response = await Send("POST", CreateRoute, new { firstName = "Casey", lastName = "Created", stateCode = "TX", timeZoneId = "America/Chicago" });

        await AssertStatus(HttpStatusCode.Created, response);
        using var created = await ReadJson(response);
        var id = created.RootElement.GetProperty("prospectId").GetGuid();
        Assert.Equal(Cast.RecruiterAId, created.RootElement.GetProperty("ownerUserId").GetGuid());
        Assert.Equal("New", created.RootElement.GetProperty("stage").GetString());

        var read = await _client.GetAsync(ProspectUrl(id));
        await AssertStatus(HttpStatusCode.OK, read);
    }

    [Fact]
    public async Task Create_WithoutAName_Is400()
    {
        await SignInAsRecruiter();

        var response = await Send("POST", CreateRoute, new { stateCode = "TX" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_AsAViewer_Is403_EvenWithAValidBody()
    {
        await SignInAsViewer();

        var response = await Send("POST", CreateRoute, new { firstName = "Casey", lastName = "Created" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateStage_MovesTheProspect()
    {
        await SignInAsRecruiter();
        var created = await Send("POST", CreateRoute, new { firstName = "Stage", lastName = "Mover" });
        await AssertStatus(HttpStatusCode.Created, created);
        using var createdBody = await ReadJson(created);
        var id = createdBody.RootElement.GetProperty("prospectId").GetGuid();

        var response = await Send("PUT", $"{ProspectUrl(id)}/stage", new { stage = "Engaged" });

        await AssertStatus(HttpStatusCode.OK, response);
        using var body = await ReadJson(response);
        Assert.Equal("Engaged", body.RootElement.GetProperty("stage").GetString());
    }

    /// <summary>A prospect becomes handed off through the hand-off, never by setting the stage. That rule is raised inside the service, so it is a 422.</summary>
    [Fact]
    public async Task UpdateStage_ToHandedOff_Is422()
    {
        await SignInAsRecruiter();

        var response = await Send("PUT", $"{ProspectUrl(Cast.ProspectAId)}/stage", new { stage = "HandedOff" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task UpdateStage_ToAnUnknownName_Is400()
    {
        await SignInAsRecruiter();

        var response = await Send("PUT", $"{ProspectUrl(Cast.ProspectAId)}/stage", new { stage = "Nonsense" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

}
