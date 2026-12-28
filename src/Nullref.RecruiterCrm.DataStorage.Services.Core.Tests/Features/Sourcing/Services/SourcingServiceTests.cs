using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Sourcing.Services;

public class SourcingServiceTests : TestBase
{
    private readonly FakeNpiDataGateway _gateway = new();
    private readonly SourcingService _sut;

    public SourcingServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<SourcingService>(access, _gateway);
        SignInAs(RecruiterA1.Id);
    }

    private async Task<List<DbEntity.Prospect>> Prospects()
        => await context.Prospect.AsNoTracking().ToListAsync();

    // ---------------------------------------------------------------------------- Search

    [Fact]
    public async Task Search_Criteria_PassesNormalisedCriteriaToTheGateway()
    {
        // Arrange
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));

        // Act
        await _sut.Search(new SourcingSearchQueryModel { LastName = "  Smi ", StateFilter = ["ga", " tx"], PageSize = 10, PageNumber = 2 });

        // Assert
        var call = Assert.Single(_gateway.SearchCalls);
        Assert.Equal("Smi", call.LastName);
        Assert.Equal(new[] { "GA", "TX" }, call.States);
        Assert.Equal(2, call.PageNumber);
        Assert.Equal(10, call.PageSize);
    }

    [Fact]
    public async Task Search_Matches_ReturnsThePageWithTotals()
    {
        // Arrange
        for (var i = 0; i < 3; i++)
            _gateway.Providers.Add(FakeNpiDataGateway.Provider($"100000000{i}", $"Smith{i}"));

        // Act
        var result = await _sut.Search(new SourcingSearchQueryModel { LastName = "Smith", PageSize = 2 });

        // Assert
        Assert.Equal(2, result.Items.Count);
        Assert.Equal(3, result.TotalItems);
        Assert.Equal(2, result.TotalPages);
        Assert.All(result.Items, x => Assert.False(x.IsAlreadyProspect));
    }

    [Fact]
    public async Task Search_ProviderAlreadyAProspectOfTheCaller_IsFlaggedWithTheProspectId()
    {
        // Arrange
        var mine = AddProspect(RecruiterA1.Id, npi: "1000000001");
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.Search(new SourcingSearchQueryModel { LastName = "Smith" });

        // Assert
        var hit = Assert.Single(result.Items);
        Assert.True(hit.IsAlreadyProspect);
        Assert.Equal(mine.Id, hit.ExistingProspectId);
    }

    [Fact]
    public async Task Search_ProviderAlreadyAProspectOfAnotherRecruiter_IsFlaggedButTheIdIsHidden()
    {
        // Arrange
        AddProspect(RecruiterB1.Id, npi: "1000000001");
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.Search(new SourcingSearchQueryModel { LastName = "Smith" });

        // Assert
        var hit = Assert.Single(result.Items);
        Assert.True(hit.IsAlreadyProspect);
        Assert.Null(hit.ExistingProspectId);
    }

    [Fact]
    public async Task Search_NoCriteria_ThrowsValidationAndNeverCallsNpiData()
    {
        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Search(new SourcingSearchQueryModel()));
        Assert.Empty(_gateway.SearchCalls);
    }

    [Fact]
    public async Task Search_RadiusWithoutZip_ThrowsValidation()
    {
        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.Search(new SourcingSearchQueryModel { LastName = "Smith", RadiusMiles = 25 }));
    }

    [Fact]
    public async Task Search_PagePastTheResultWindow_ThrowsValidation()
    {
        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.Search(new SourcingSearchQueryModel { LastName = "Smith", PageNumber = 101, PageSize = 100 }));
    }

    [Fact]
    public async Task Search_GatewayFails_ThrowsValidationCarryingTheGatewayMessage()
    {
        // Arrange
        _gateway.Fail = true;

        // Act
        var exception = await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.Search(new SourcingSearchQueryModel { LastName = "Smith" }));

        // Assert
        Assert.Contains(_gateway.FailureMessage, exception.ToString());
    }

    [Fact]
    public async Task Search_Viewer_IsForbidden()
    {
        // Arrange
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Search(new SourcingSearchQueryModel { LastName = "Smith" }));
        Assert.Empty(_gateway.SearchCalls);
    }

    [Fact]
    public async Task Search_Anonymous_IsUnauthorized()
    {
        // Arrange
        SignOut();

        // Act / Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Search(new SourcingSearchQueryModel { LastName = "Smith" }));
    }

    // ---------------------------------------------------------------------------- Add

    [Fact]
    public async Task Add_NewNpi_CreatesAProspectOwnedByTheCallerInStageNew()
    {
        // Arrange
        Now = new DateTime(2026, 6, 1, 15, 0, 0, DateTimeKind.Utc);
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith", "Pat", "GA"));

        // Act
        var result = await _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001"] });

        // Assert
        var item = Assert.Single(result.Items);
        Assert.True(item.Added);
        var stored = Assert.Single(await Prospects());
        Assert.Equal(item.ProspectId, stored.Id);
        Assert.Equal("1000000001", stored.Npi);
        Assert.Equal("Smith", stored.LastName);
        Assert.Equal("Pat", stored.FirstName);
        Assert.Equal(RecruiterA1.Id, stored.OwnerUserId);
        Assert.Equal(ProspectStageConstants.New, stored.Stage);
        Assert.Equal(Now, stored.StageChangedTimestamp);
        Assert.Equal("GA", stored.StateCode);
        Assert.Equal("America/New_York", stored.TimeZoneId);
        Assert.Equal("207Q00000X", stored.TaxonomyCode);
        Assert.Equal("Family Medicine", stored.Specialty);
    }

    [Fact]
    public async Task Add_PracticeInAStateSpanningZones_LeavesTheTimeZoneUnknown()
    {
        // Arrange
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith", state: "TX"));

        // Act
        await _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001"] });

        // Assert
        var stored = Assert.Single(await Prospects());
        Assert.Equal("TX", stored.StateCode);
        Assert.Null(stored.TimeZoneId);
    }

    [Fact]
    public async Task Add_NpiThatIsAlreadyAProspect_IsNotDuplicatedAndNpiDataIsNotAskedForIt()
    {
        // Arrange
        var existing = AddProspect(RecruiterA1.Id, npi: "1000000001");
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001"] });

        // Assert
        var item = Assert.Single(result.Items);
        Assert.False(item.Added);
        Assert.Equal(existing.Id, item.ProspectId);
        Assert.Single(await Prospects());
        Assert.Empty(_gateway.FindCalls);
    }

    [Fact]
    public async Task Add_NpiThatIsAnotherRecruitersProspect_IsNotDuplicatedAndTheIdIsHidden()
    {
        // Arrange
        AddProspect(RecruiterB1.Id, npi: "1000000001");
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001"] });

        // Assert
        var item = Assert.Single(result.Items);
        Assert.False(item.Added);
        Assert.Null(item.ProspectId);
        Assert.Single(await Prospects());
    }

    [Fact]
    public async Task Add_SameNpiTwiceInOneRequest_AddsItOnce()
    {
        // Arrange
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));

        // Act
        var result = await _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001", " 1000000001 "] });

        // Assert
        Assert.Single(result.Items);
        Assert.Single(await Prospects());
    }

    [Fact]
    public async Task Add_MixOfNewExistingAndUnknown_ReportsEachAndAddsOnlyTheNewOne()
    {
        // Arrange
        AddProspect(RecruiterA1.Id, npi: "1000000001");
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Existing"));
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000002", "Fresh"));
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001", "1000000002", "1000000003"] });

        // Assert
        Assert.Equal(3, result.Items.Count);
        Assert.False(result.Items.Single(x => x.Npi == "1000000001").Added);
        Assert.True(result.Items.Single(x => x.Npi == "1000000002").Added);
        Assert.False(result.Items.Single(x => x.Npi == "1000000003").Added);
        Assert.Equal(2, (await Prospects()).Count);
        Assert.Equal(new[] { "1000000002", "1000000003" }, Assert.Single(_gateway.FindCalls));
    }

    [Fact]
    public async Task Add_ImportPracticePhone_CreatesAPracticeLineThatIsNeverPrimaryOrVerified()
    {
        // Arrange
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith", phone: "(404) 555-0100 x12"));

        // Act
        await _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001"], ImportPracticePhone = true });

        // Assert
        var point = Assert.Single(await context.ContactPoint.AsNoTracking().ToListAsync());
        Assert.Equal(ContactPointTypeConstants.Phone, point.Type);
        Assert.Equal(ContactPointKindConstants.Practice, point.Kind);
        Assert.Equal(ContactPointSourceConstants.Nppes, point.Source);
        Assert.Equal("+14045550100", point.Value);
        Assert.Equal("(404) 555-0100 x12", point.EnteredValue);
        Assert.False(point.IsPrimary);
        Assert.False(point.IsVerified);
        Assert.True(point.IsActive);
        Assert.Equal((await Prospects()).Single().Id, point.ProspectId);
    }

    [Fact]
    public async Task Add_ImportPracticePhoneOff_CreatesNoContactPoint()
    {
        // Arrange
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith", phone: "(404) 555-0100"));

        // Act
        await _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001"], ImportPracticePhone = false });

        // Assert
        Assert.Empty(await context.ContactPoint.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Add_PracticePhoneThatIsNotAPhoneNumber_StillAddsTheProspectWithoutAContactPoint()
    {
        // Arrange
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith", phone: "call the front desk"));

        // Act
        var result = await _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001"], ImportPracticePhone = true });

        // Assert
        Assert.True(Assert.Single(result.Items).Added);
        Assert.Empty(await context.ContactPoint.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Add_GatewayFails_ThrowsAndAddsNothing()
    {
        // Arrange
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));
        _gateway.Fail = true;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001"] }));
        Assert.Empty(await Prospects());
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345678AB")]
    [InlineData("")]
    public async Task Add_MalformedNpi_ThrowsValidation(string npi)
    {
        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Add(new AddSourcedProspectsModel { NpiList = [npi] }));
    }

    [Fact]
    public async Task Add_EmptyList_ThrowsValidation()
    {
        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Add(new AddSourcedProspectsModel()));
    }

    [Fact]
    public async Task Add_MoreThanTheLimit_ThrowsValidation()
    {
        // Arrange
        var tooMany = Enumerable.Range(0, AddSourcedProspectsModel.MaxItems + 1).Select(i => (1_000_000_000L + i).ToString()).ToList();

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Add(new AddSourcedProspectsModel { NpiList = tooMany }));
    }

    [Fact]
    public async Task Add_KnownBrand_StampsTheBrandOnTheProspect()
    {
        // Arrange
        var brand = AddBrand();
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));
        context.ChangeTracker.Clear();

        // Act
        await _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001"], BrandId = brand.Id });

        // Assert
        Assert.Equal(brand.Id, (await Prospects()).Single().BrandId);
    }

    [Fact]
    public async Task Add_UnknownBrand_ThrowsNotFoundAndAddsNothing()
    {
        // Arrange
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001"], BrandId = Guid.NewGuid() }));
        Assert.Empty(await Prospects());
    }

    [Fact]
    public async Task Add_Viewer_IsForbiddenAndAddsNothing()
    {
        // Arrange
        SignInAs(Viewer.Id);
        _gateway.Providers.Add(FakeNpiDataGateway.Provider("1000000001", "Smith"));

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Add(new AddSourcedProspectsModel { NpiList = ["1000000001"] }));
        Assert.Empty(await Prospects());
    }
}
