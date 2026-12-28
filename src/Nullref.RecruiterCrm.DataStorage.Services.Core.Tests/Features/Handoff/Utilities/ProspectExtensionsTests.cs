using Nullref.RecruiterCrm.Integrations.Hirehub.Services;
using Nullref.RecruiterCrm.Integrations.Hirehub.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Handoff.Utilities;

public class ProspectExtensionsTests : TestBase
{
    public ProspectExtensionsTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
    }

    private async Task<DbEntity.Prospect> Load(DbEntity.Prospect prospect)
        => await context.Prospect.AsNoTracking().Include(x => x.ContactPointList).SingleAsync(x => x.Id == prospect.Id);

    [Fact]
    public async Task HandoffEmail_PrefersThePrimaryPersonalAddress_AndIgnoresPracticeAndInactiveOnes()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Email, "desk@clinic.example.com", ContactPointKindConstants.Practice, isPrimary: true);
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Email, "old@example.com", isPrimary: true, isActive: false);
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Email, "second@example.com");
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Email, "main@example.com", isPrimary: true);

        // Act
        var email = (await Load(prospect)).ContactPointList.HandoffEmail();

        // Assert
        Assert.Equal("main@example.com", email?.Value);
    }

    [Fact]
    public async Task HandoffPhone_IsAPersonalNumber_NeverAPracticeLine()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone, "+14045550100", ContactPointKindConstants.Practice, isPrimary: true);

        // Act and assert
        Assert.Null((await Load(prospect)).ContactPointList.HandoffPhone());
    }

    [Fact]
    public async Task ToHirehubCandidate_WithNoEmail_IsNull()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone, "+14045550123");

        // Act and assert
        Assert.Null((await Load(prospect)).ToHirehubCandidate(Guid.NewGuid()));
    }

    [Fact]
    public async Task ToHirehubCandidate_UsesTheProspectIdAsTheExternalId_AndCarriesOnlyContactDetails()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, lastName: "Okafor");
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Email, "pat@example.com");
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone, "+14045550123");
        var handoffId = Guid.NewGuid();

        // Act
        var candidate = (await Load(prospect)).ToHirehubCandidate(handoffId);

        // Assert
        Assert.NotNull(candidate);
        Assert.Equal(prospect.Id.ToString("D"), candidate.ExternalId);
        Assert.Equal(handoffId, candidate.HandoffId);
        Assert.Equal("Pat", candidate.FirstName);
        Assert.Equal("Okafor", candidate.LastName);
        Assert.Equal("pat@example.com", candidate.Email);
        Assert.Equal("+14045550123", candidate.Phone);
    }

    [Fact]
    public void Clip_TrimsAndCuts()
    {
        Assert.Null(HirehubText.Clip("   ", 10));
        Assert.Equal("abc", HirehubText.Clip("  abc ", 10));
        Assert.Equal("abcd", HirehubText.Clip("abcdefgh", 4));
    }

    [Fact]
    public void ToUtc_TreatsAnUnspecifiedKindAsUtc()
    {
        var value = new DateTime(2026, 3, 10, 17, 0, 0, DateTimeKind.Unspecified);

        Assert.Equal(TimeSpan.Zero, HirehubText.ToUtc(value).Offset);
        Assert.Equal(17, HirehubText.ToUtc(value).Hour);
    }

    [Fact]
    public void ExternalId_IsTheGuidInDFormat()
    {
        var id = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

        Assert.Equal("0f8fad5b-d9cb-469f-a165-70867728950e", HirehubExternalId.For(id));
    }

    [Fact]
    public void FatalCodes_AreTheOnesThatFailEveryRecordTheSameWay()
    {
        Assert.True(HirehubGateway.IsFatal(401, null));
        Assert.True(HirehubGateway.IsFatal(429, null));
        Assert.True(HirehubGateway.IsFatal(403, "integration_client_inactive"));
        Assert.False(HirehubGateway.IsFatal(422, "validation_failed"));
        Assert.False(HirehubGateway.IsFatal(500, null));
    }
}
