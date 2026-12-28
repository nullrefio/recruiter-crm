namespace Nullref.RecruiterCrm.WebsiteApi.Tests;

/// <summary>
/// The generated OpenAPI document.
/// </summary>
/// <remarks>
/// Swagger generation fails loudly on things nothing else notices: two actions colliding on one route, an ambiguous schema id, a parameter
/// binding it cannot describe. Fetching the document is a cheap way to catch all of it, and a broken document is also a broken client-generation
/// step for the website.
/// </remarks>
public class SwaggerSpecTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string SwaggerUrl = "api/swagger/v1/swagger.json";
    private readonly HttpClient _client;

    public SwaggerSpecTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task TheDocumentGenerates()
    {
        var response = await _client.GetAsync(SwaggerUrl);

        Assert.True(
            response.IsSuccessStatusCode,
            $"Swagger generation failed ({(int)response.StatusCode}): {await response.Content.ReadAsStringAsync()}");
    }

    /// <summary>
    /// Spot-checks that the paths the website calls are in the document: proof the controllers are discovered, not that something returned 200.
    /// </summary>
    [Theory]
    [InlineData("/api/v1/auth/login")]
    [InlineData("/api/v1/auth/me")]
    [InlineData("/api/v1/prospect")]
    [InlineData("/api/v1/prospect/{prospectId}")]
    [InlineData("/api/v1/prospect/{prospectId}/handoff")]
    [InlineData("/api/v1/prospect/{prospectId}/handoff/retry")]
    [InlineData("/api/v1/sourcing/search")]
    [InlineData("/api/v1/sequence")]
    [InlineData("/api/v1/message-template")]
    [InlineData("/api/v1/follow-up")]
    [InlineData("/api/v1/enrollment")]
    [InlineData("/api/v1/message")]
    [InlineData("/api/v1/messaging-status")]
    [InlineData("/api/v1/suppression")]
    public async Task TheDocumentDescribesTheEndpointsTheWebsiteCalls(string path)
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync(SwaggerUrl));

        Assert.True(
            document.RootElement.GetProperty("paths").TryGetProperty(path, out _),
            $"{path} is missing from the OpenAPI document.");
    }

    /// <summary>
    /// The prospect stage is documented as a string enum. A client generated from this document switches on those names, so they are
    /// contractual.
    /// </summary>
    [Fact]
    public async Task TheDocumentDescribesTheProspectStagesByName()
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync(SwaggerUrl));
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        Assert.True(schemas.TryGetProperty("ProspectStageConstants", out var stage), "ProspectStageConstants is missing from the schema components.");
        var names = stage.GetProperty("enum").EnumerateArray().Select(x => x.GetString()).ToArray();
        Assert.Contains("New", names);
        Assert.Contains("Engaged", names);
        Assert.Contains("HandedOff", names);
        Assert.DoesNotContain(names, name => int.TryParse(name, out _));
    }
}
