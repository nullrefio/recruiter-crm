using Nullref.RecruiterCrm.Integrations.Hirehub.Models;
using Nullref.RecruiterCrm.Integrations.Hirehub.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Handoff.Services;

public class HirehubHandoffSyncServiceTests : TestBase
{
    private readonly FakeHirehubGateway _gateway = new();

    public HirehubHandoffSyncServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
    }

    private HirehubSettings Settings { get; } = new() { Enabled = true, ApiToken = "hh_test", SyncBatchSize = 100, MaxAttempts = 3, RetryDelayMinutes = 15 };

    private HirehubHandoffSyncService Sut => new(NullLoggerFactory.Instance, context, Settings, _gateway);

    private DbEntity.Handoff AddHandoff(
        string email = "pat@example.com",
        string? phone = null,
        HandoffSyncStatusConstants status = HandoffSyncStatusConstants.Queued,
        int attempts = 0,
        DateTime? lastAttempt = null)
    {
        var prospect = AddProspect(RecruiterA1.Id, stage: ProspectStageConstants.HandedOff);
        if (!string.IsNullOrEmpty(email)) AddContactPoint(prospect.Id, ContactPointTypeConstants.Email, email, isPrimary: true);
        if (phone is not null) AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone, phone);

        var handoff = new DbEntity.Handoff
        {
            ProspectId = prospect.Id,
            HandedOffByUserId = RecruiterA1.Id,
            HandedOffTimestamp = Now.AddMinutes(-30),
            SyncStatus = status,
            SyncAttemptCount = attempts,
            LastSyncAttemptTimestamp = lastAttempt,
        };
        context.Handoff.Add(handoff);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return handoff;
    }

    private Task<DbEntity.Handoff> Reload(DbEntity.Handoff handoff) => context.Handoff.AsNoTracking().SingleAsync(x => x.Id == handoff.Id);

    // ------------------------------------------------------------------------------- success

    [Fact]
    public async Task SyncQueued_PushesTheCandidate_AndRecordsHirehubsId()
    {
        // Arrange
        var handoff = AddHandoff(phone: "+14045550123");

        // Act
        var result = await Sut.SyncQueued(Now);

        // Assert
        Assert.Equal(1, result.Created);
        Assert.False(result.Aborted);

        var sent = Assert.Single(_gateway.Sent);
        Assert.Equal(handoff.ProspectId.ToString("D"), sent.ExternalId);
        Assert.Equal("pat@example.com", sent.Email);
        Assert.Equal("+14045550123", sent.Phone);
        Assert.Equal("Pat", sent.FirstName);

        var stored = await Reload(handoff);
        Assert.Equal(HandoffSyncStatusConstants.Synced, stored.SyncStatus);
        Assert.Equal(1, stored.SyncAttemptCount);
        Assert.Equal(Now, stored.SyncedTimestamp);
        Assert.False(string.IsNullOrWhiteSpace(stored.HirehubCandidateId));
        Assert.Null(stored.LastError);
    }

    [Fact]
    public async Task SyncQueued_PushesNothingThatIsNotACandidateField()
    {
        // Arrange: a prospect with notes, a stage and consent: none of it may be in the payload
        var handoff = AddHandoff();
        var model = typeof(HirehubCandidate).GetProperties().Select(x => x.Name).OrderBy(x => x).ToArray();

        // Act
        await Sut.SyncQueued(Now);

        // Assert
        Assert.Equal(
            new[] { "Email", "ExternalId", "FirstName", "HandoffId", "LastName", "Phone", "ProspectId", "SourceUpdated" },
            model);
        Assert.Single(_gateway.Sent);
        Assert.Equal(handoff.Id, _gateway.Sent.Single().HandoffId);
    }

    [Fact]
    public async Task SyncQueued_ARepeatPush_IsHarmless()
    {
        // Arrange: pushed once, then queued again (a retry) with nothing changed
        var handoff = AddHandoff();
        await Sut.SyncQueued(Now);
        context.ChangeTracker.Clear();
        var row = await context.Handoff.SingleAsync(x => x.Id == handoff.Id);
        row.SyncStatus = HandoffSyncStatusConstants.Queued;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        var result = await Sut.SyncQueued(Now.AddMinutes(10));

        // Assert: HireHub said Unchanged; the row is Synced and clean
        Assert.Equal(1, result.Unchanged);
        Assert.Equal(0, result.Failed);
        var stored = await Reload(handoff);
        Assert.Equal(HandoffSyncStatusConstants.Synced, stored.SyncStatus);
        Assert.Null(stored.LastError);
    }

    [Fact]
    public async Task SyncQueued_ASyncedHandOff_IsNotPushedAgain()
    {
        // Arrange
        AddHandoff(status: HandoffSyncStatusConstants.Synced, attempts: 1);

        // Act
        var result = await Sut.SyncQueued(Now);

        // Assert
        Assert.Equal(0, result.Planned);
        Assert.Empty(_gateway.Batches);
    }

    // ------------------------------------------------------------------------------- off

    [Fact]
    public async Task SyncQueued_WhileTheIntegrationIsOff_SendsNothingAndLeavesTheRowsQueued()
    {
        // Arrange
        Settings.Enabled = false;
        var handoff = AddHandoff();

        // Act
        var result = await Sut.SyncQueued(Now);

        // Assert
        Assert.True(result.Aborted);
        Assert.Empty(_gateway.Batches);
        var stored = await Reload(handoff);
        Assert.Equal(HandoffSyncStatusConstants.Queued, stored.SyncStatus);
        Assert.Equal(0, stored.SyncAttemptCount);
    }

    [Fact]
    public async Task SyncQueued_WhenTheGatewayReportsSkipped_LeavesTheRowAsItWas()
    {
        // Arrange
        _gateway.Off = true;
        var handoff = AddHandoff();

        // Act
        await Sut.SyncQueued(Now);

        // Assert
        var stored = await Reload(handoff);
        Assert.Equal(HandoffSyncStatusConstants.Queued, stored.SyncStatus);
        Assert.Equal(0, stored.SyncAttemptCount);
    }

    // ------------------------------------------------------------------------------- failure

    [Fact]
    public async Task SyncQueued_AFailure_IsRecordedNotThrown()
    {
        // Arrange
        _gateway.FailWithCode = "validation_failed";
        var handoff = AddHandoff();

        // Act
        var result = await Sut.SyncQueued(Now);

        // Assert
        Assert.Equal(1, result.Failed);
        Assert.False(result.Aborted);
        var stored = await Reload(handoff);
        Assert.Equal(HandoffSyncStatusConstants.Failed, stored.SyncStatus);
        Assert.Equal(1, stored.SyncAttemptCount);
        Assert.Equal(Now, stored.LastSyncAttemptTimestamp);
        Assert.Contains("validation_failed", stored.LastError);
        Assert.Null(stored.SyncedTimestamp);
    }

    [Fact]
    public async Task SyncQueued_AFailedHandOff_WaitsForTheRetryDelay_ThenSucceeds()
    {
        // Arrange
        _gateway.FailWithCode = "validation_failed";
        var handoff = AddHandoff();
        await Sut.SyncQueued(Now);
        context.ChangeTracker.Clear();
        _gateway.FailWithCode = null;

        // Act: five minutes later it is too soon; sixteen minutes later it is due
        var tooSoon = await Sut.SyncQueued(Now.AddMinutes(5));
        context.ChangeTracker.Clear();
        var due = await Sut.SyncQueued(Now.AddMinutes(16));

        // Assert
        Assert.Equal(0, tooSoon.Planned);
        Assert.Equal(1, due.Created);
        var stored = await Reload(handoff);
        Assert.Equal(HandoffSyncStatusConstants.Synced, stored.SyncStatus);
        Assert.Equal(2, stored.SyncAttemptCount);
        Assert.Null(stored.LastError);
    }

    [Fact]
    public async Task SyncQueued_StopsRetryingAtTheAttemptLimit()
    {
        // Arrange: already failed three times, the limit
        AddHandoff(status: HandoffSyncStatusConstants.Failed, attempts: 3, lastAttempt: Now.AddDays(-1));

        // Act
        var result = await Sut.SyncQueued(Now);

        // Assert
        Assert.Equal(0, result.Planned);
        Assert.Empty(_gateway.Batches);
    }

    [Fact]
    public async Task SyncQueued_AFatalFailure_StopsTheRun_AndDoesNotUseUpAttempts()
    {
        // Arrange: a bad token fails every hand-off the same way
        _gateway.FailWithCode = "token_not_bound_to_client";
        _gateway.Fatal = true;
        Settings.SyncBatchSize = 1;
        var first = AddHandoff("a@example.com");
        var second = AddHandoff("b@example.com");

        // Act
        var result = await Sut.SyncQueued(Now);

        // Assert: one batch only, both rows still have all their attempts
        Assert.True(result.Aborted);
        Assert.Single(_gateway.Batches);
        var storedFirst = await Reload(first);
        Assert.Equal(HandoffSyncStatusConstants.Failed, storedFirst.SyncStatus);
        Assert.Equal(0, storedFirst.SyncAttemptCount);
        Assert.Equal(HandoffSyncStatusConstants.Queued, (await Reload(second)).SyncStatus);
    }

    [Fact]
    public async Task SyncQueued_AProspectThatLostItsEmail_FailsWithoutCallingHireHub()
    {
        // Arrange
        var handoff = AddHandoff(email: "");

        // Act
        var result = await Sut.SyncQueued(Now);

        // Assert
        Assert.Equal(1, result.Failed);
        Assert.Empty(_gateway.Batches);
        var stored = await Reload(handoff);
        Assert.Equal(HandoffSyncStatusConstants.Failed, stored.SyncStatus);
        Assert.Equal(HirehubHandoffSyncService.NoEmailMessage, stored.LastError);
    }

    // ------------------------------------------------------------------------------- batching

    [Fact]
    public async Task SyncQueued_SendsInBatchesOfTheConfiguredSize_OldestFirst()
    {
        // Arrange
        Settings.SyncBatchSize = 2;
        var handoffs = new[] { AddHandoff("a@example.com"), AddHandoff("b@example.com"), AddHandoff("c@example.com") };

        // Act
        var result = await Sut.SyncQueued(Now);

        // Assert
        Assert.Equal(3, result.Created);
        Assert.Equal(new[] { 2, 1 }, _gateway.Batches.Select(x => x.Count).ToArray());
        Assert.All(handoffs, h => Assert.Equal(HandoffSyncStatusConstants.Synced, Reload(h).Result.SyncStatus));
    }
}
