using Nullref.Common.SwaggerGeneration;

namespace Nullref.RecruiterCrm.WebsiteApi.Tests;

/// <summary>
/// Keeps the committed API contract, <c>Nullref.RecruiterCrm.Website/openapi.json</c>, which the website's TypeScript types are generated
/// from, in step with the code (standards.md section 16).
/// </summary>
/// <remarks>
/// <para>
/// <b>Debug</b>: regenerates the file from the running API whenever it differs, so a developer who changed an endpoint gets the new contract by
/// running the tests. Commit it (and regenerate the website types) in the same change as the endpoint. This is also how the file is created the
/// first time: <b>it does not exist yet</b>, because it can only be produced by running the API and none could be run when step 12 was written.
/// It must never be written by hand.
/// </para>
/// <para>
/// <b>Release / CI</b>: never writes; fails if the committed file is missing or stale. Failing on a missing file is deliberate: a contract nobody
/// generated is not a contract the website can be built against.
/// </para>
/// <para>
/// To create it: <c>dotnet test Nullref.RecruiterCrm.WebsiteApi.Tests -c Debug --filter FullyQualifiedName~ApiSpecTest</c> from <c>src/</c>.
/// </para>
/// </remarks>
public class ApiSpecTest : IClassFixture<CustomWebApplicationFactory>
{
    private const string SwaggerUrl = "api/swagger/v1/swagger.json";
    private readonly HttpClient _client;

    public ApiSpecTest(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task TheCommittedContract_IsCurrent()
    {
        var swaggerFile = LocateContract();

#if DEBUG
        var result = await new JsonGenerator().Generate(new JsonGeneratorConfiguration
        {
            Client = _client,
            SwaggerFile = swaggerFile,
            SwaggerUrl = SwaggerUrl,
        });
        Assert.True(true, result.WasOverwrite ? $"{swaggerFile} was regenerated: commit it." : "Contract unchanged.");
#else
        Assert.True(
            File.Exists(swaggerFile),
            $"{swaggerFile} does not exist. Run the tests once in Debug to generate it, then commit it with the website's generated client.");

        var live = await _client.GetStringAsync(SwaggerUrl);
        var committed = await File.ReadAllTextAsync(swaggerFile);
        Assert.True(
            new JsonGenerator().IsSwaggerMatch(committed, live),
            $"{swaggerFile} is stale. Run the tests in Debug to regenerate it, then regenerate the website's client and commit both.");
#endif
    }

    /// <summary>
    /// Finds the website folder above the test binaries and returns where its contract lives, whether or not the file exists yet.
    /// </summary>
    private static string LocateContract()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var website = Path.Combine(dir.FullName, "Nullref.RecruiterCrm.Website");
            if (Directory.Exists(website))
                return Path.Combine(website, "openapi.json");
        }

        throw new DirectoryNotFoundException("Could not find the Nullref.RecruiterCrm.Website folder above " + AppContext.BaseDirectory);
    }
}
