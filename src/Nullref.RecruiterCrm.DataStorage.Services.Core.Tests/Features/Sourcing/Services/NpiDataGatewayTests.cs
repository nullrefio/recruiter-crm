using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Gateway;
using Api = Nullref.NpiData.ApiClient;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Sourcing.Services;

/// <summary>
/// The gateway's promise is that it never throws. These tests cannot prove the mapping of criteria onto NpiData's 51 named
/// parameters (that needs a fake <c>IProviderClient</c> or a live NpiData); the compiler checks the names, nothing checks the values.
/// </summary>
public class NpiDataGatewayTests
{
    private static NpiSearchCriteria Criteria() => new() { LastName = "Smith" };

    [Fact]
    public async Task Search_NoClientConfigured_ReturnsAFailureSayingSoAndDoesNotThrow()
    {
        // Arrange
        var sut = new NpiDataGateway(NullLoggerFactory.Instance);

        // Act
        var outcome = await sut.Search(Criteria());

        // Assert
        Assert.False(outcome.Succeeded);
        Assert.Contains("not configured", outcome.Message);
    }

    [Fact]
    public async Task Find_NoClientConfigured_ReturnsAFailureSayingSoAndDoesNotThrow()
    {
        // Arrange
        var sut = new NpiDataGateway(NullLoggerFactory.Instance);

        // Act
        var outcome = await sut.Find(["1000000001"]);

        // Assert
        Assert.False(outcome.Succeeded);
        Assert.Contains("not configured", outcome.Message);
    }

    [Fact]
    public async Task Search_NullCriteria_ReturnsAFailureAndDoesNotThrow()
    {
        // Arrange
        var sut = new NpiDataGateway(NullLoggerFactory.Instance);

        // Act
        var outcome = await sut.Search(null!);

        // Assert
        Assert.False(outcome.Succeeded);
    }

    [Fact]
    public async Task Find_EmptyList_SucceedsWithNoItemsWithoutCallingNpiData()
    {
        // Arrange
        var sut = new NpiDataGateway(NullLoggerFactory.Instance);

        // Act
        var outcome = await sut.Find([]);

        // Assert
        Assert.True(outcome.Succeeded);
        Assert.Empty(outcome.Items);
    }

    [Fact]
    public async Task Find_MoreThanTheLimit_ReturnsAFailure()
    {
        // Arrange
        var sut = new NpiDataGateway(NullLoggerFactory.Instance);
        var tooMany = Enumerable.Range(0, NpiDataGateway.MaxFindItems + 1).Select(i => (1_000_000_000L + i).ToString()).ToList();

        // Act
        var outcome = await sut.Find(tooMany);

        // Assert
        Assert.False(outcome.Succeeded);
    }

    [Fact]
    public async Task Search_NpiDataUnreachable_ReturnsAFailureAndDoesNotThrow()
    {
        // Arrange: nothing listens on port 1 of the loopback address, so the request is refused at once.
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        var sut = new NpiDataGateway(NullLoggerFactory.Instance, new Api.NpiDataClient("http://127.0.0.1:1", http));

        // Act
        var outcome = await sut.Search(Criteria());

        // Assert
        Assert.False(outcome.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(outcome.Message));
    }

    [Fact]
    public async Task Find_NpiDataUnreachable_ReturnsAFailureAndDoesNotThrow()
    {
        // Arrange
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        var sut = new NpiDataGateway(NullLoggerFactory.Instance, new Api.NpiDataClient("http://127.0.0.1:1", http));

        // Act
        var outcome = await sut.Find(["1000000001"]);

        // Assert
        Assert.False(outcome.Succeeded);
    }

    [Fact]
    public async Task NullGateway_Search_SucceedsWithNoResults()
    {
        // Arrange
        var sut = new NullNpiDataGateway();

        // Act
        var outcome = await sut.Search(Criteria());

        // Assert
        Assert.True(outcome.Succeeded);
        Assert.Empty(outcome.Items);
        Assert.Equal(0, outcome.TotalItems);
    }
}
