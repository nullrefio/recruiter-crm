using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Enrollment.Services;

public class EnrollmentServiceTests : TestBase
{
    private readonly EnrollmentService _sut;
    private readonly DbEntity.Sequence _sequence;

    public EnrollmentServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        Now = new DateTime(2026, 3, 10, 17, 0, 0, DateTimeKind.Utc);
        _sut = GetService<EnrollmentService>(access);

        var sms = AddTemplate(ChannelConstants.Sms);
        var email = AddTemplate(ChannelConstants.Email);
        _sequence = AddSequence(TeamLead.Id, name: "Cold outreach");
        AddStep(_sequence, sms, 1, delayHours: 4);
        AddStep(_sequence, email, 2, delayHours: 48);
        context.ChangeTracker.Clear();
    }

    private static EnrollProspectsModel Ids(params Guid[] ids) => new() { ProspectIds = ids.ToList() };

    // ------------------------------------------------------------------------------------------ Enroll

    [Fact]
    public async Task Enroll_OwnProspect_StartsAtStepZeroAndWaitsForTheFirstDelay()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Enroll(_sequence.Id, Ids(prospect.Id));

        // Assert
        var row = Assert.Single(result.Items);
        Assert.True(row.Enrolled);
        var stored = await context.Enrollment.AsNoTracking().SingleAsync();
        Assert.Equal(row.EnrollmentId, stored.Id);
        Assert.Equal(EnrollmentStatusConstants.Active, stored.Status);
        Assert.Equal(0, stored.CurrentStepNumber);
        Assert.Equal(Now.AddHours(4), stored.NextSendTimestamp);
        Assert.Equal(RecruiterA1.Id, stored.EnrolledByUserId);
    }

    [Theory]
    [InlineData(ProspectStageConstants.DoNotContact)]
    [InlineData(ProspectStageConstants.NotInterested)]
    [InlineData(ProspectStageConstants.HandedOff)]
    public async Task Enroll_IneligibleStage_IsRefusedAndNothingIsStored(ProspectStageConstants stage)
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, stage: stage);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Enroll(_sequence.Id, Ids(prospect.Id));

        // Assert
        Assert.False(result.Items.Single().Enrolled);
        Assert.Empty(await context.Enrollment.ToListAsync());
    }

    [Theory]
    [InlineData(ProspectStageConstants.New)]
    [InlineData(ProspectStageConstants.Contacted)]
    [InlineData(ProspectStageConstants.Engaged)]
    [InlineData(ProspectStageConstants.Interested)]
    public async Task Enroll_EligibleStage_IsEnrolled(ProspectStageConstants stage)
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, stage: stage);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Enroll(_sequence.Id, Ids(prospect.Id));

        // Assert
        Assert.True(result.Items.Single().Enrolled);
    }

    [Fact]
    public async Task Enroll_AlreadyRunningInTheSequence_IsRefused()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddEnrollment(prospect.Id, _sequence.Id, EnrollmentStatusConstants.Paused);
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Enroll(_sequence.Id, Ids(prospect.Id));

        // Assert
        Assert.False(result.Items.Single().Enrolled);
        Assert.Equal(1, await context.Enrollment.CountAsync());
    }

    [Fact]
    public async Task Enroll_AfterAnEarlierEnrollmentEnded_IsAllowed()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddEnrollment(prospect.Id, _sequence.Id, EnrollmentStatusConstants.Completed, currentStepNumber: 2);
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Enroll(_sequence.Id, Ids(prospect.Id));

        // Assert
        Assert.True(result.Items.Single().Enrolled);
        Assert.Equal(2, await context.Enrollment.CountAsync());
    }

    [Fact]
    public async Task Enroll_ProspectOfAnotherTeam_IsReportedAsNotFoundWithoutStoppingTheOthers()
    {
        // Arrange
        var mine = AddProspect(RecruiterA1.Id);
        var theirs = AddProspect(RecruiterB1.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Enroll(_sequence.Id, Ids(theirs.Id, mine.Id));

        // Assert
        Assert.Equal(new[] { false, true }, result.Items.Select(x => x.Enrolled).ToArray());
        Assert.Equal("Prospect not found.", result.Items[0].Message);
        Assert.Equal(mine.Id, (await context.Enrollment.AsNoTracking().SingleAsync()).ProspectId);
    }

    [Fact]
    public async Task Enroll_DuplicateIdsInTheRequest_AreEnrolledOnce()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Enroll(_sequence.Id, Ids(prospect.Id, prospect.Id));

        // Assert
        Assert.Single(result.Items);
        Assert.Equal(1, await context.Enrollment.CountAsync());
    }

    [Fact]
    public async Task Enroll_SwitchedOffSequence_Throws()
    {
        // Arrange
        var off = AddSequence(TeamLead.Id, isActive: false);
        AddStep(off, AddTemplate(), 1);
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Enroll(off.Id, Ids(prospect.Id)));
    }

    [Fact]
    public async Task Enroll_SequenceWithNoSteps_Throws()
    {
        // Arrange
        var empty = AddSequence(TeamLead.Id);
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Enroll(empty.Id, Ids(prospect.Id)));
    }

    [Fact]
    public async Task Enroll_Viewer_IsForbidden()
    {
        // Arrange
        var prospect = AddProspect(Viewer.Id);
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Enroll(_sequence.Id, Ids(prospect.Id)));
    }

    [Fact]
    public async Task Enroll_NoProspects_Throws()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Enroll(_sequence.Id, Ids()));
    }

    [Fact]
    public async Task Enroll_TeamLeadForATeammatesProspect_Works()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Enroll(_sequence.Id, Ids(prospect.Id));

        // Assert
        Assert.True(result.Items.Single().Enrolled);
    }

    // ------------------------------------------------------------------------------------------ Pause, Resume, Remove

    [Fact]
    public async Task Pause_ActiveEnrollment_IsPausedAndKeepsItsPlace()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var enrollment = AddEnrollment(prospect.Id, _sequence.Id, currentStepNumber: 1, nextSendTimestamp: Now.AddHours(10));
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Pause(enrollment.Id);

        // Assert
        Assert.Equal(EnrollmentStatusConstants.Paused, result.Status);
        Assert.Equal(1, result.CurrentStepNumber);
        Assert.Equal(2, result.StepCount);
    }

    [Fact]
    public async Task Pause_CompletedEnrollment_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var enrollment = AddEnrollment(prospect.Id, _sequence.Id, EnrollmentStatusConstants.Completed, 2);
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Pause(enrollment.Id));
    }

    [Fact]
    public async Task Resume_StepThatFellDueWhilePaused_BecomesDueNow()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var enrollment = AddEnrollment(prospect.Id, _sequence.Id, EnrollmentStatusConstants.Paused, 1, nextSendTimestamp: Now.AddDays(-3));
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Resume(enrollment.Id);

        // Assert
        Assert.Equal(EnrollmentStatusConstants.Active, result.Status);
        Assert.Equal(Now, (await context.Enrollment.AsNoTracking().SingleAsync()).NextSendTimestamp);
    }

    [Fact]
    public async Task Resume_StepNotYetDue_KeepsItsTime()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var enrollment = AddEnrollment(prospect.Id, _sequence.Id, EnrollmentStatusConstants.Paused, 1, nextSendTimestamp: Now.AddDays(1));
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act
        await _sut.Resume(enrollment.Id);

        // Assert
        Assert.Equal(Now.AddDays(1), (await context.Enrollment.AsNoTracking().SingleAsync()).NextSendTimestamp);
    }

    [Fact]
    public async Task Resume_ClearsTheReasonThatAnAutomaticPauseLeftBehind()
    {
        // Arrange: the dispatcher pauses an enrolment after repeated failures and says why in the stopped-reason column.
        var prospect = AddProspect(RecruiterA1.Id);
        var enrollment = AddEnrollment(prospect.Id, _sequence.Id, EnrollmentStatusConstants.Paused, 0);
        var tracked = await context.Enrollment.SingleAsync(x => x.Id == enrollment.Id);
        tracked.StoppedReason = "Step 1 failed 3 times (last error: Twilio21211). Fix the cause, then resume.";
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Resume(enrollment.Id);

        // Assert
        Assert.Equal(EnrollmentStatusConstants.Active, result.Status);
        Assert.Null(result.StoppedReason);
        Assert.Null((await context.Enrollment.AsNoTracking().SingleAsync()).StoppedReason);
    }

    [Fact]
    public async Task Remove_ActiveEnrollment_EndsItWithAReasonAndNoNextSend()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var enrollment = AddEnrollment(prospect.Id, _sequence.Id);
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Remove(enrollment.Id);

        // Assert
        Assert.Equal(EnrollmentStatusConstants.Completed, result.Status);
        Assert.Equal($"Removed by {RecruiterA1.FirstName} {RecruiterA1.LastName}", result.StoppedReason);
        Assert.Null(result.NextSendTimestamp);
        var stored = await context.Enrollment.AsNoTracking().SingleAsync();
        Assert.Equal(Now, stored.CompletedTimestamp);
    }

    [Fact]
    public async Task Remove_AlreadyEnded_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var enrollment = AddEnrollment(prospect.Id, _sequence.Id, EnrollmentStatusConstants.StoppedByReply, 1);
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Remove(enrollment.Id));
    }

    [Fact]
    public async Task Pause_EnrollmentOfAnotherTeamsProspect_IsNotFound()
    {
        // Arrange
        var prospect = AddProspect(RecruiterB1.Id);
        var enrollment = AddEnrollment(prospect.Id, _sequence.Id);
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Pause(enrollment.Id));
    }

    // ------------------------------------------------------------------------------------------ Get

    [Fact]
    public async Task Get_List_IsScopedToVisibleProspectsAndFilters()
    {
        // Arrange
        var mine = AddProspect(RecruiterA1.Id);
        var theirs = AddProspect(RecruiterB1.Id);
        var ended = AddProspect(RecruiterA1.Id);
        var live = AddEnrollment(mine.Id, _sequence.Id);
        AddEnrollment(theirs.Id, _sequence.Id);
        AddEnrollment(ended.Id, _sequence.Id, EnrollmentStatusConstants.Completed, 2);
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act
        var all = await _sut.Get(new EnrollmentListQueryModel());
        var onlyActive = await _sut.Get(new EnrollmentListQueryModel { StatusFilter = [EnrollmentStatusConstants.Active] });

        // Assert
        Assert.Equal(2, all.TotalItems);
        Assert.Equal(new[] { live.Id }, onlyActive.Items.Select(x => x.EnrollmentId).ToArray());
        Assert.Equal("Cold outreach", onlyActive.Items[0].SequenceName);
        Assert.Equal(2, onlyActive.Items[0].StepCount);
    }
}
