using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Sourcing.Services;

public class SavedSearchServiceTests : TestBase
{
    private readonly FakeNpiDataGateway _gateway = new();
    private readonly SavedSearchService _sut;

    public SavedSearchServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        var sourcing = GetService<SourcingService>(access, _gateway);
        _sut = GetService<SavedSearchService>(access, sourcing);
        SignInAs(RecruiterA1.Id);
    }

    private static WriteSavedSearchModel Write(string name = "Georgia family medicine", string lastName = "Smith")
        => new()
        {
            Name = name,
            Query = new SourcingSearchQueryModel { LastName = lastName, StateFilter = ["GA"], PageSize = 5, PageNumber = 3 },
        };

    [Fact]
    public async Task Create_ValidQuery_RoundTripsThroughJsonWithoutPaging()
    {
        // Act
        var created = await _sut.Create(Write());
        context.ChangeTracker.Clear();
        var fetched = await _sut.Get(created.SavedSearchId);

        // Assert
        Assert.Equal("Georgia family medicine", fetched.Name);
        Assert.Equal("Smith", fetched.Query.LastName);
        Assert.Equal(new[] { "GA" }, fetched.Query.StateFilter);
        Assert.Equal(1, fetched.Query.PageNumber);
        Assert.Equal(SourcingSearchQueryModel.DefaultPageSize, fetched.Query.PageSize);
        Assert.Null(fetched.LastRunTimestamp);
    }

    [Fact]
    public async Task Create_QueryWithNoCriteria_ThrowsValidation()
    {
        // Arrange
        var model = new WriteSavedSearchModel { Name = "Everything", Query = new SourcingSearchQueryModel() };

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
        Assert.Empty(await context.SavedSearch.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Create_BeyondTheLimit_Throws()
    {
        // Arrange
        for (var i = 0; i < SavedSearchService.MaxSavedSearchesPerUser; i++)
            await _sut.Create(Write($"Search {i}"));
        context.ChangeTracker.Clear();

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(Write("One too many")));
    }

    [Fact]
    public async Task Get_ReturnsOnlyTheCallersOwnSearches()
    {
        // Arrange
        await _sut.Create(Write("Mine"));
        SignInAs(RecruiterA2.Id);
        await _sut.Create(Write("Theirs"));
        context.ChangeTracker.Clear();

        // Act
        SignInAs(RecruiterA1.Id);
        var first = await _sut.Get();
        SignInAs(RecruiterA2.Id);
        var second = await _sut.Get();

        // Assert
        Assert.Equal(new[] { "Mine" }, first.Items.Select(x => x.Name));
        Assert.Equal(new[] { "Theirs" }, second.Items.Select(x => x.Name));
    }

    [Fact]
    public async Task Get_ByIdOfAnotherUsersSearch_IsNotFound()
    {
        // Arrange
        SignInAs(RecruiterA2.Id);
        var theirs = await _sut.Create(Write("Theirs"));
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Get(theirs.SavedSearchId));
    }

    [Fact]
    public async Task Update_OwnSearch_ChangesItAndForgetsTheOldResultCount()
    {
        // Arrange
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));
        var created = await _sut.Create(Write());
        await _sut.Run(created.SavedSearchId, new SavedSearchRunModel());
        context.ChangeTracker.Clear();

        // Act
        var updated = await _sut.Update(created.SavedSearchId, Write("Renamed", "Jones"));

        // Assert
        Assert.Equal("Renamed", updated.Name);
        Assert.Equal("Jones", updated.Query.LastName);
        Assert.Null(updated.LastResultCount);
        Assert.Null(updated.LastRunTimestamp);
    }

    [Fact]
    public async Task Update_AnotherUsersSearch_IsNotFoundAndLeavesItAlone()
    {
        // Arrange
        SignInAs(RecruiterA2.Id);
        var theirs = await _sut.Create(Write("Theirs"));
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Update(theirs.SavedSearchId, Write("Hijacked")));
        Assert.Equal("Theirs", (await context.SavedSearch.AsNoTracking().SingleAsync()).Name);
    }

    [Fact]
    public async Task Delete_OwnSearch_RemovesIt()
    {
        // Arrange
        var created = await _sut.Create(Write());
        context.ChangeTracker.Clear();

        // Act
        await _sut.Delete(created.SavedSearchId);

        // Assert
        Assert.Empty(await context.SavedSearch.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Delete_AnotherUsersSearch_IsNotFoundAndKeepsIt()
    {
        // Arrange
        SignInAs(RecruiterA2.Id);
        var theirs = await _sut.Create(Write("Theirs"));
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Delete(theirs.SavedSearchId));
        Assert.Single(await context.SavedSearch.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Run_OwnSearch_SendsTheStoredCriteriaAndThePageAndStampsTheRun()
    {
        // Arrange
        Now = new DateTime(2026, 7, 2, 10, 0, 0, DateTimeKind.Utc);
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000002", "Smithson"));
        var created = await _sut.Create(Write());
        context.ChangeTracker.Clear();

        // Act
        var results = await _sut.Run(created.SavedSearchId, new SavedSearchRunModel { PageNumber = 2, PageSize = 1 });

        // Assert
        var call = Assert.Single(_gateway.SearchCalls);
        Assert.Equal("Smith", call.LastName);
        Assert.Equal(new[] { "GA" }, call.States);
        Assert.Equal(2, call.PageNumber);
        Assert.Equal(1, call.PageSize);
        Assert.Equal(2, results.TotalItems);
        context.ChangeTracker.Clear();
        var stored = await context.SavedSearch.AsNoTracking().SingleAsync();
        Assert.Equal(Now, stored.LastRunTimestamp);
        Assert.Equal(2, stored.LastResultCount);
    }

    [Fact]
    public async Task Run_GatewayFails_DoesNotStampTheRun()
    {
        // Arrange
        var created = await _sut.Create(Write());
        context.ChangeTracker.Clear();
        _gateway.Fail = true;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Run(created.SavedSearchId, new SavedSearchRunModel()));
        var stored = await context.SavedSearch.AsNoTracking().SingleAsync();
        Assert.Null(stored.LastRunTimestamp);
        Assert.Null(stored.LastResultCount);
    }

    [Fact]
    public async Task Run_AnotherUsersSearch_IsNotFoundAndNpiDataIsNotAsked()
    {
        // Arrange
        SignInAs(RecruiterA2.Id);
        var theirs = await _sut.Create(Write("Theirs"));
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Run(theirs.SavedSearchId, new SavedSearchRunModel()));
        Assert.Empty(_gateway.SearchCalls);
    }

    [Fact]
    public async Task Get_RowWhoseJsonNoLongerReads_ShowsAnEmptySearchInsteadOfThrowing()
    {
        // Arrange
        context.SavedSearch.Add(new DbEntity.SavedSearch { OwnerUserId = RecruiterA1.Id, Name = "Corrupt", CriteriaJson = "{ not json" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.Get();

        // Assert
        var item = Assert.Single(result.Items);
        Assert.Equal("Corrupt", item.Name);
        Assert.False(item.Query.HasCriteria());
    }

    [Fact]
    public async Task Get_Viewer_IsForbidden()
    {
        // Arrange
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Get());
    }
}
