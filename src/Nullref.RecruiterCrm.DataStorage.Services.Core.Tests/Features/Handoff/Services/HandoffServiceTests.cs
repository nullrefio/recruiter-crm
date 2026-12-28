using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Handoff.Services;

public class HandoffServiceTests : TestBase
{
    private readonly HandoffService _sut;

    public HandoffServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<HandoffService>(access);
    }

    private DbEntity.Prospect AddHandoffReady(Guid ownerId, ProspectStageConstants stage = ProspectStageConstants.Interested)
    {
        var prospect = AddProspect(ownerId, stage: stage);
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Email, "pat@example.com");
        return prospect;
    }

    private Task<DbEntity.Prospect> Reload(DbEntity.Prospect prospect) => context.Prospect.AsNoTracking().SingleAsync(x => x.Id == prospect.Id);

    // ------------------------------------------------------------------------------- success

    [Fact]
    public async Task HandOff_AnInterestedProspectWithAPersonalEmail_MovesToHandedOffAndQueuesThePush()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.HandOff(prospect.Id);

        // Assert
        Assert.Equal(HandoffSyncStatusConstants.Queued, result.SyncStatus);
        Assert.Equal(prospect.Id, result.ProspectId);
        Assert.Equal(RecruiterA1.Id, result.HandedOffByUserId);
        Assert.Equal(0, result.SyncAttemptCount);
        Assert.Null(result.HirehubCandidateId);

        var stored = await Reload(prospect);
        Assert.Equal(ProspectStageConstants.HandedOff, stored.Stage);
        Assert.Equal(Now, stored.StageChangedTimestamp);

        var handoff = await context.Handoff.AsNoTracking().SingleAsync();
        Assert.Equal(HandoffSyncStatusConstants.Queued, handoff.SyncStatus);
        Assert.Equal(Now, handoff.HandedOffTimestamp);
    }

    [Fact]
    public async Task HandOff_SendsNothingAndLogsANote()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        await _sut.HandOff(prospect.Id);

        // Assert: no message row of any kind, and the timeline says what happened
        Assert.Empty(await context.Message.AsNoTracking().ToListAsync());
        var note = Assert.Single(await context.Activity.AsNoTracking().ToListAsync());
        Assert.Equal(ActivityTypeConstants.Note, note.Type);
        Assert.Equal(RecruiterA1.Id, note.LoggedByUserId);
        Assert.Equal(prospect.Id, note.ProspectId);
    }

    [Fact]
    public async Task HandOff_EndsRunningSequences_SoNoFurtherStepIsSent()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id);
        var sequence = AddSequence(TeamLead.Id);
        var active = AddEnrollment(prospect.Id, sequence.Id);
        var paused = AddEnrollment(prospect.Id, AddSequence(TeamLead.Id).Id, EnrollmentStatusConstants.Paused);
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        await _sut.HandOff(prospect.Id);

        // Assert
        foreach (var id in new[] { active.Id, paused.Id })
        {
            var enrollment = await context.Enrollment.AsNoTracking().SingleAsync(x => x.Id == id);
            Assert.Equal(EnrollmentStatusConstants.Completed, enrollment.Status);
            Assert.Null(enrollment.NextSendTimestamp);
            Assert.Equal(Now, enrollment.CompletedTimestamp);
            Assert.Equal(HandoffExtensions.StoppedReason, enrollment.StoppedReason);
        }
    }

    [Fact]
    public async Task HandOff_DoesNotTouchConsent()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id);
        var point = AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone, "+14045550123");
        var consent = AddConsent(point, ChannelConstants.Sms);
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        await _sut.HandOff(prospect.Id);

        // Assert
        var stored = await context.ConsentRecord.AsNoTracking().SingleAsync(x => x.Id == consent.Id);
        Assert.Equal(ConsentStatusConstants.Granted, stored.Status);
        Assert.Null(stored.WithdrawnTimestamp);
    }

    [Fact]
    public async Task HandOff_Twice_ChangesNothingTheSecondTime()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();
        var first = await _sut.HandOff(prospect.Id);
        context.ChangeTracker.Clear();
        Now = Now.AddHours(3);

        // Act
        var second = await _sut.HandOff(prospect.Id);

        // Assert
        Assert.Equal(first.HandoffId, second.HandoffId);
        Assert.Equal(first.HandedOffTimestamp, second.HandedOffTimestamp);
        Assert.Single(await context.Handoff.AsNoTracking().ToListAsync());
        Assert.Single(await context.Activity.AsNoTracking().ToListAsync());
    }

    // ------------------------------------------------------------------------------- refusals

    [Fact]
    public async Task HandOff_WithoutAPersonalEmail_IsRefusedAndNothingChanges()
    {
        // Arrange: a phone number only
        var prospect = AddProspect(RecruiterA1.Id, stage: ProspectStageConstants.Interested);
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone, "+14045550123");
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        var error = await Assert.ThrowsAsync<RequestValidationException>(() => _sut.HandOff(prospect.Id));

        // Assert
        Assert.Contains("personal email", string.Join(" ", error.Errors.Values.SelectMany(x => x).Select(x => x.Message)), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ProspectStageConstants.Interested, (await Reload(prospect)).Stage);
        Assert.Empty(await context.Handoff.AsNoTracking().ToListAsync());
        Assert.Empty(await context.Activity.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task HandOff_WithOnlyAPracticeOrInactiveEmail_IsRefused()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, stage: ProspectStageConstants.Interested);
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Email, "desk@clinic.example.com", ContactPointKindConstants.Practice);
        AddContactPoint(prospect.Id, ContactPointTypeConstants.Email, "old@example.com", isActive: false);
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act and assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.HandOff(prospect.Id));
        Assert.Empty(await context.Handoff.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task HandOff_ADoNotContactProspect_IsRefused()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id, ProspectStageConstants.DoNotContact);
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act and assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.HandOff(prospect.Id));
        Assert.Equal(ProspectStageConstants.DoNotContact, (await Reload(prospect)).Stage);
        Assert.Empty(await context.Handoff.AsNoTracking().ToListAsync());
    }

    // ------------------------------------------------------------------------------- who

    [Fact]
    public async Task HandOff_AnotherRecruitersProspect_IsNotFoundAndNothingChanges()
    {
        // Arrange
        var theirs = AddHandoffReady(RecruiterA2.Id);
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act and assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.HandOff(theirs.Id));
        Assert.Equal(ProspectStageConstants.Interested, (await Reload(theirs)).Stage);
        Assert.Empty(await context.Handoff.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task HandOff_ATeamLeadCanHandOffAProspectOfTheirTeam()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id);
        SignInAs(TeamLead.Id);
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.HandOff(prospect.Id);

        // Assert
        Assert.Equal(TeamLead.Id, result.HandedOffByUserId);
    }

    [Fact]
    public async Task HandOff_AViewer_IsForbidden()
    {
        // Arrange
        var prospect = AddHandoffReady(Viewer.Id);
        SignInAs(Viewer.Id);
        context.ChangeTracker.Clear();

        // Act and assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.HandOff(prospect.Id));
    }

    [Fact]
    public async Task HandOff_Anonymous_IsUnauthorized()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id);
        SignOut();
        context.ChangeTracker.Clear();

        // Act and assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.HandOff(prospect.Id));
    }

    // ------------------------------------------------------------------------------- Get and Retry

    [Fact]
    public async Task Get_BeforeAnyHandOff_IsNotFound()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act and assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Get(prospect.Id));
    }

    [Fact]
    public async Task Get_AfterAHandOff_ReturnsIt_ButNotToSomeoneWhoCannotSeeTheProspect()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();
        var made = await _sut.HandOff(prospect.Id);
        context.ChangeTracker.Clear();

        // Act
        var found = await _sut.Get(prospect.Id);
        SignInAs(RecruiterB1.Id);

        // Assert
        Assert.Equal(made.HandoffId, found.HandoffId);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Get(prospect.Id));
    }

    [Fact]
    public async Task Retry_AFailedHandOff_IsQueuedAgainWithTheCountReset()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id, ProspectStageConstants.HandedOff);
        var handoff = new DbEntity.Handoff
        {
            ProspectId = prospect.Id,
            HandedOffByUserId = RecruiterA1.Id,
            HandedOffTimestamp = Now,
            SyncStatus = HandoffSyncStatusConstants.Failed,
            SyncAttemptCount = 5,
            LastSyncAttemptTimestamp = Now,
            LastError = "validation_failed: bad",
        };
        context.Handoff.Add(handoff);
        context.SaveChanges();
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.Retry(prospect.Id);

        // Assert
        Assert.Equal(HandoffSyncStatusConstants.Queued, result.SyncStatus);
        Assert.Equal(0, result.SyncAttemptCount);
    }

    [Fact]
    public async Task Retry_ASyncedHandOff_IsLeftAlone()
    {
        // Arrange
        var prospect = AddHandoffReady(RecruiterA1.Id, ProspectStageConstants.HandedOff);
        context.Handoff.Add(new DbEntity.Handoff
        {
            ProspectId = prospect.Id,
            HandedOffByUserId = RecruiterA1.Id,
            HandedOffTimestamp = Now,
            SyncStatus = HandoffSyncStatusConstants.Synced,
            SyncedTimestamp = Now,
            SyncAttemptCount = 1,
        });
        context.SaveChanges();
        SignInAs(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.Retry(prospect.Id);

        // Assert
        Assert.Equal(HandoffSyncStatusConstants.Synced, result.SyncStatus);
    }
}
