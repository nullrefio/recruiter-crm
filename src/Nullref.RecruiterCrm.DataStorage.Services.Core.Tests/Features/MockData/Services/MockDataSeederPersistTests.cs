using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;
using Nullref.RecruiterCrm.MockData;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.MockData.Services;

/// <summary>
/// The seeder writing to a database (the in-memory one here; PostgreSQL is not exercised), and the real contact check reading what it
/// wrote. The second half is the point of the demo data: each showcase prospect must get exactly the answer its description promises.
/// </summary>
public class MockDataSeederPersistTests : TestBase
{
    public MockDataSeederPersistTests(ITestOutputHelper outputHelper) : base(outputHelper, seedCast: false)
    {
        Now = MockDataFixture.Now;
    }

    private async Task<MockDataSet> SeedSmallAsync(bool purge = false)
    {
        var options = MockDataFixture.Options(small: true);
        options.PurgeData = purge;
        var set = await MockDataSeeder.Seed(context, options);
        context.ChangeTracker.Clear();
        return set;
    }

    private async Task<Guid> ShowcaseId(int number)
        => await context.Prospect.Where(x => x.Npi == MockDataSeeder.ShowcaseNpi(number)).Select(x => x.Id).SingleAsync();

    // ------------------------------------------------------------------------------------------ writing

    [Fact]
    public async Task Seed_SmallTest_WritesEveryRowOfTheBuiltSet()
    {
        // Act
        var set = await SeedSmallAsync();

        // Assert
        Assert.Equal(set.Brands.Count, await context.Brand.CountAsync());
        Assert.Equal(set.Teams.Count, await context.Team.CountAsync());
        Assert.Equal(set.Users.Count, await context.AppUser.CountAsync());
        Assert.Equal(set.Templates.Count, await context.MessageTemplate.CountAsync());
        Assert.Equal(set.Sequences.Count, await context.Sequence.CountAsync());
        Assert.Equal(set.Steps.Count, await context.SequenceStep.CountAsync());
        Assert.Equal(set.SavedSearches.Count, await context.SavedSearch.CountAsync());
        Assert.Equal(set.Prospects.Count, await context.Prospect.CountAsync());
        Assert.Equal(set.AllContactPoints.Count(), await context.ContactPoint.CountAsync());
        Assert.Equal(set.AllConsents.Count(), await context.ConsentRecord.CountAsync());
        Assert.Equal(set.AllSuppressions.Count(), await context.Suppression.CountAsync());
        Assert.Equal(set.AllEnrollments.Count(), await context.Enrollment.CountAsync());
        Assert.Equal(set.AllMessages.Count(), await context.Message.CountAsync());
        Assert.Equal(set.AllActivities.Count(), await context.Activity.CountAsync());
        Assert.Equal(set.AllFollowUps.Count(), await context.FollowUpTask.CountAsync());
        Assert.Equal(set.Prospects.Count(x => x.Handoff is not null), await context.Handoff.CountAsync());
    }

    [Fact]
    public async Task Seed_Twice_WithoutPurge_AddsNothingTheSecondTime()
    {
        // Arrange
        await SeedSmallAsync();
        var messages = await context.Message.CountAsync();
        var users = await context.AppUser.CountAsync();

        // Act
        await SeedSmallAsync();

        // Assert
        Assert.Equal(messages, await context.Message.CountAsync());
        Assert.Equal(users, await context.AppUser.CountAsync());
        Assert.Equal(MockDataSeeder.ShowcaseCount, await context.Prospect.CountAsync());
    }

    [Fact]
    public async Task Seed_WithPurge_RemovesWhatWasThereFirst()
    {
        // Arrange
        await SeedSmallAsync();
        context.Brand.Add(new DbEntity.Brand { Code = "STRAY", Name = "Stray brand", SortOrder = 99, IsActive = true });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        var set = await SeedSmallAsync(purge: true);

        // Assert
        Assert.False(await context.Brand.AnyAsync(x => x.Code == "STRAY"));
        Assert.Equal(set.Brands.Count, await context.Brand.CountAsync());
        Assert.Equal(set.AllMessages.Count(), await context.Message.CountAsync());
    }

    [Fact]
    public async Task Seed_StampsEachRowWithTheTimeItShouldReadAsCreated_NotTheClock()
    {
        // Act
        var set = await SeedSmallAsync();

        // Assert
        var old = set.AllMessages.OrderBy(x => x.SentTimestamp).First(x => x.SentTimestamp < MockDataFixture.Now.AddDays(-5));
        var stored = await context.Message.SingleAsync(x => x.Id == old.Id);
        Assert.Equal(set.CreatedAt[old], stored.CreatedTimestamp);
        Assert.Equal(MockDataSeeder.AuditUser, stored.CreatedBy);
        Assert.True(await context.Message.AnyAsync(x => x.CreatedTimestamp < MockDataFixture.Now.AddDays(-5)));
        Assert.Equal(set.CreatedAt[set.Users[0]], (await context.AppUser.SingleAsync(x => x.Id == set.Users[0].Id)).CreatedTimestamp);
    }

    [Fact]
    public async Task Seed_ReassemblesTheOutboxInTheOrderItHappened()
    {
        // Arrange
        var set = await SeedSmallAsync();
        var prospect = set.Prospects.First(x => x.Messages.Count >= 3);

        // Act
        var stored = await context.Message.Where(x => x.ProspectId == prospect.Prospect.Id).OrderBy(x => x.CreatedTimestamp).ToListAsync();

        // Assert
        Assert.Equal(prospect.Messages.Count, stored.Count);
        Assert.Equal(
            prospect.Messages.OrderBy(x => set.CreatedAt[x]).Select(x => x.Id),
            stored.Select(x => x.Id));
    }

    [Fact]
    public async Task Seed_DefaultPassword_SignsEveryUserIn()
    {
        // Arrange: no fixed hash here, so the real PBKDF2 hash is made once and shared.
        var options = MockDataFixture.Options(small: true, passwordHash: null);

        // Act
        await MockDataSeeder.Seed(context, options);

        // Assert
        var hashes = await context.AppUser.Select(x => x.PasswordHash).Distinct().ToListAsync();
        var hash = Assert.Single(hashes);
        Assert.True(PasswordHasher.Verify(MockDataOptions.DemoPassword, hash));
        Assert.False(PasswordHasher.Verify("not-the-password-1", hash));
        Assert.Null(PasswordPolicy.Validate(MockDataOptions.DemoPassword));
    }

    // ------------------------------------------------------------------------------------------ the real contact check

    [Theory]
    [InlineData(1, ContactDecisionReasonConstants.Allowed, ContactDecisionReasonConstants.Allowed)]
    [InlineData(2, ContactDecisionReasonConstants.Allowed, ContactDecisionReasonConstants.Allowed)]
    [InlineData(3, ContactDecisionReasonConstants.NoConsent, ContactDecisionReasonConstants.NoConsent)]
    [InlineData(4, ContactDecisionReasonConstants.Suppressed, ContactDecisionReasonConstants.Suppressed)]
    [InlineData(5, ContactDecisionReasonConstants.PracticeLineNotTextable, ContactDecisionReasonConstants.Allowed)]
    [InlineData(6, ContactDecisionReasonConstants.TimeZoneUnknown, ContactDecisionReasonConstants.Allowed)]
    [InlineData(7, ContactDecisionReasonConstants.Suppressed, ContactDecisionReasonConstants.Allowed)]
    [InlineData(8, ContactDecisionReasonConstants.DoNotContactStage, ContactDecisionReasonConstants.DoNotContactStage)]
    [InlineData(9, ContactDecisionReasonConstants.Allowed, ContactDecisionReasonConstants.Allowed)]
    [InlineData(10, ContactDecisionReasonConstants.Allowed, ContactDecisionReasonConstants.Allowed)]
    [InlineData(12, ContactDecisionReasonConstants.Allowed, ContactDecisionReasonConstants.Allowed)]
    [InlineData(15, ContactDecisionReasonConstants.Allowed, ContactDecisionReasonConstants.ContactPointInactive)]
    public async Task CanContact_ShowcaseProspect_GetsTheAnswerItsDescriptionPromises(int number, ContactDecisionReasonConstants sms, ContactDecisionReasonConstants email)
    {
        // Arrange
        await SeedSmallAsync();
        var gate = GetService<ContactGateService>();
        var id = await ShowcaseId(number);

        // Act
        var text = await gate.CanContact(id, ChannelConstants.Sms);
        var mail = await gate.CanContact(id, ChannelConstants.Email);

        // Assert
        Assert.Equal(sms, text.Reason);
        Assert.Equal(email, mail.Reason);
        Assert.Equal(sms == ContactDecisionReasonConstants.Allowed, text.Allowed);
        Assert.Equal(email == ContactDecisionReasonConstants.Allowed, mail.Allowed);
    }

    [Fact]
    public async Task CanContact_EveryDoNotContactProspect_IsRefusedOnBothChannels()
    {
        // Arrange
        var options = MockDataFixture.Options(prospects: 150);
        options.PurgeData = false;
        var set = await MockDataSeeder.Seed(context, options);
        context.ChangeTracker.Clear();
        var gate = GetService<ContactGateService>();

        // Act + Assert
        var marked = set.Prospects.Where(x => x.Prospect.Stage == ProspectStageConstants.DoNotContact).ToList();
        Assert.NotEmpty(marked);
        foreach (var bundle in marked)
        {
            Assert.Equal(ContactDecisionReasonConstants.DoNotContactStage, (await gate.CanContact(bundle.Prospect.Id, ChannelConstants.Sms)).Reason);
            Assert.Equal(ContactDecisionReasonConstants.DoNotContactStage, (await gate.CanContact(bundle.Prospect.Id, ChannelConstants.Email)).Reason);
        }
    }

    [Fact]
    public async Task CanContact_AcrossTheRandomProspects_ShowsEveryKindOfRefusal()
    {
        // Arrange
        var options = MockDataFixture.Options(prospects: 250);
        options.PurgeData = false;
        var set = await MockDataSeeder.Seed(context, options);
        context.ChangeTracker.Clear();
        var gate = GetService<ContactGateService>();

        // Act
        var reasons = new HashSet<ContactDecisionReasonConstants>();
        foreach (var bundle in set.Prospects)
        {
            reasons.Add((await gate.CanContact(bundle.Prospect.Id, ChannelConstants.Sms)).Reason);
            reasons.Add((await gate.CanContact(bundle.Prospect.Id, ChannelConstants.Email)).Reason);
        }

        // Assert
        foreach (var reason in new[]
                 {
                     ContactDecisionReasonConstants.Allowed, ContactDecisionReasonConstants.NoConsent, ContactDecisionReasonConstants.Suppressed,
                     ContactDecisionReasonConstants.PracticeLineNotTextable, ContactDecisionReasonConstants.TimeZoneUnknown,
                     ContactDecisionReasonConstants.DoNotContactStage, ContactDecisionReasonConstants.NoContactPoint,
                 })
        {
            Assert.Contains(reason, reasons);
        }
    }
}
