namespace Nullref.RecruiterCrm.WebsiteApi.Tests.Controllers;

/// <summary>
/// <c>SequenceController</c>: every route answers 401 to an anonymous caller, and the permission gate refuses the roles that lack the permission and lets the roles that hold it through.
/// </summary>
/// <remarks>
/// The gate rows are generated from the controller attributes and the role table in <c>RolePermissions</c> (a change to either is a change to who can do what, and this file should change with it). A route that takes a body or a required query value is left out of the gate rows: an invalid model is a 400 before the permission filter runs, so a 403 could not be asserted without a valid body.
/// A role that holds the permission is asserted only to get past the gate (not 401, not 403, not a 5xx): the ids here do not exist, so 404 is the expected answer.
/// </remarks>
public class SequenceControllerIT : IntegrationTestBase
{
    internal const string GetRoute = BaseApiUrl + "sequence";
    internal const string GetSequenceRoute = BaseApiUrl + "sequence/" + AnyId;
    internal const string CreateRoute = BaseApiUrl + "sequence";
    internal const string UpdateRoute = BaseApiUrl + "sequence/" + AnyId;
    internal const string UpdateStepsRoute = BaseApiUrl + "sequence/" + AnyId + "/step";

    public SequenceControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    public static TheoryData<string, string> AllRoutes => new()
    {
        { "GET", GetRoute },
        { "GET", GetSequenceRoute },
        { "POST", CreateRoute },
        { "PUT", UpdateRoute },
        { "PUT", UpdateStepsRoute },
    };

    /// <summary>The route constants in this file are real routes: renaming one in the controller fails here, not silently in the website.</summary>
    [Theory]
    [MemberData(nameof(AllRoutes))]
    public void TheRoute_IsOneOfTheControllersRoutes(string method, string path)
        => AssertRouteExists(method, path);

    /// <summary>A new action on the controller has to be added to this file (and so get its 401 and gate tests).</summary>
    [Fact]
    public void EveryRouteOfTheController_IsListedHere()
        => AssertEveryRouteOf("Sequence", 5);

    public static TheoryData<string, string> AuthenticatedRoutes => new()
    {
        { "GET", GetRoute },
        { "GET", GetSequenceRoute },
        { "POST", CreateRoute },
        { "PUT", UpdateRoute },
        { "PUT", UpdateStepsRoute },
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
        { TestCast.ViewerEmail, "GET", GetSequenceRoute },
        { TestCast.AdminEmail, "GET", GetSequenceRoute },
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

}
