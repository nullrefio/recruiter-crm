using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Sequence.Services;

public class SequenceServiceTests : TestBase
{
    private readonly SequenceService _sut;

    public SequenceServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<SequenceService>(access);
    }

    private static WriteSequenceStepModel Step(DbEntity.MessageTemplate template, int delayHours = 24, int start = 9, int end = 17)
        => new()
        {
            Channel = template.Channel,
            MessageTemplateId = template.Id,
            DelayHours = delayHours,
            SendWindowStartHour = start,
            SendWindowEndHour = end,
        };

    private static CreateSequenceModel NewSequence(string name, params WriteSequenceStepModel[] steps)
        => new() { Name = name, Description = "Three touches", Steps = steps.ToList() };

    // ------------------------------------------------------------------------------------------ Create

    [Fact]
    public async Task Create_TwoSteps_NumbersThemByPositionAndOwnsItByTheCaller()
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        var email = AddTemplate(ChannelConstants.Email);
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Create(NewSequence("Cold outreach", Step(sms, 0), Step(email, 48)));

        // Assert
        Assert.Equal(TeamLead.Id, result.OwnerUserId);
        Assert.True(result.IsActive);
        Assert.Equal(new[] { 1, 2 }, result.Steps.Select(x => x.StepNumber).ToArray());
        Assert.Equal(new[] { ChannelConstants.Sms, ChannelConstants.Email }, result.Steps.Select(x => x.Channel).ToArray());
        Assert.Equal(48, result.Steps[1].DelayHours);
        Assert.Equal(sms.Name, result.Steps[0].MessageTemplateName);
        Assert.True(result.CanEditSteps);
    }

    [Fact]
    public async Task Create_NoSteps_Throws()
    {
        // Arrange
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(NewSequence("Empty")));
        Assert.Empty(await context.Sequence.ToListAsync());
    }

    [Fact]
    public async Task Create_TemplateOfTheOtherChannel_ThrowsNamingTheStep()
    {
        // Arrange
        var email = AddTemplate(ChannelConstants.Email);
        SignInAs(TeamLead.Id);
        var step = Step(email);
        step.Channel = ChannelConstants.Sms;

        // Act
        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(NewSequence("Mismatch", step)));

        // Assert
        Assert.Contains("Step 1", string.Join(" ", ex.Errors.Values.SelectMany(x => x).Select(x => x.Message)));
        Assert.Empty(await context.Sequence.ToListAsync());
    }

    [Fact]
    public async Task Create_InactiveTemplate_Throws()
    {
        // Arrange
        var off = AddTemplate(isActive: false);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(NewSequence("Off template", Step(off))));
    }

    [Fact]
    public async Task Create_UnknownTemplate_Throws()
    {
        // Arrange
        SignInAs(TeamLead.Id);
        var step = new WriteSequenceStepModel { Channel = ChannelConstants.Sms, MessageTemplateId = Guid.NewGuid() };

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(NewSequence("Ghost", step)));
    }

    [Theory]
    [InlineData(7, 17)]   // opens before texting is allowed
    [InlineData(9, 22)]   // closes after texting is allowed
    public async Task Create_TextWindowOutsideTextingHours_Throws(int start, int end)
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(NewSequence("Late texts", Step(sms, 0, start, end))));
    }

    [Fact]
    public async Task Create_EmailWindowMayUseTheEarlyHours()
    {
        // Arrange
        var email = AddTemplate(ChannelConstants.Email);
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Create(NewSequence("Early email", Step(email, 0, 6, 22)));

        // Assert
        Assert.Equal(6, result.Steps[0].SendWindowStartHour);
    }

    [Fact]
    public async Task Create_WindowThatClosesBeforeItOpens_Throws()
    {
        // Arrange
        var email = AddTemplate(ChannelConstants.Email);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(NewSequence("Backwards", Step(email, 0, 17, 9))));
    }

    [Fact]
    public async Task Create_MoreThanTheMaximumSteps_Throws()
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        SignInAs(TeamLead.Id);
        var steps = Enumerable.Range(0, WriteSequenceStepsModelBase.MaxSteps + 1).Select(_ => Step(sms)).ToArray();

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(NewSequence("Endless", steps)));
    }

    [Fact]
    public async Task Create_DuplicateName_ThrowsEntityExists()
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        AddSequence(TeamLead.Id, name: "Cold outreach");
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityExistsException>(() => _sut.Create(NewSequence("Cold outreach", Step(sms))));
    }

    [Fact]
    public async Task Create_Recruiter_IsForbidden()
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(NewSequence("Mine", Step(sms))));
    }

    // ------------------------------------------------------------------------------------------ Update

    [Fact]
    public async Task Update_AnotherLeadsSequence_IsForbidden()
    {
        // Arrange
        var otherLead = AddUser(UserRoleConstants.TeamLead, TeamB.Id);
        var sequence = AddSequence(otherLead.Id);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Update(sequence.Id, new UpdateSequenceModel { Name = "Mine now", IsActive = true }));
    }

    [Fact]
    public async Task Update_AdminOnSomeoneElsesSequence_Works()
    {
        // Arrange
        var sequence = AddSequence(TeamLead.Id);
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.Update(sequence.Id, new UpdateSequenceModel { Name = "Renamed", Description = "d", IsActive = false });

        // Assert
        Assert.Equal("Renamed", result.Name);
        Assert.False(result.IsActive);
        Assert.Equal(TeamLead.Id, result.OwnerUserId);
    }

    [Fact]
    public async Task Update_SwitchOnWithNoSteps_Throws()
    {
        // Arrange
        var sequence = AddSequence(TeamLead.Id, isActive: false);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Update(sequence.Id, new UpdateSequenceModel { Name = sequence.Name, IsActive = true }));
    }

    [Fact]
    public async Task Update_SwitchOnWithAnInactiveTemplate_Throws()
    {
        // Arrange
        var off = AddTemplate(isActive: false);
        var sequence = AddSequence(TeamLead.Id, isActive: false);
        AddStep(sequence, off, 1);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Update(sequence.Id, new UpdateSequenceModel { Name = sequence.Name, IsActive = true }));
    }

    [Fact]
    public async Task Update_NameOfAnotherSequence_ThrowsEntityExists()
    {
        // Arrange
        AddSequence(TeamLead.Id, name: "Taken");
        var sequence = AddSequence(TeamLead.Id, name: "Mine");
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityExistsException>(() => _sut.Update(sequence.Id, new UpdateSequenceModel { Name = "Taken", IsActive = true }));
    }

    // ------------------------------------------------------------------------------------------ ReplaceSteps

    [Fact]
    public async Task ReplaceSteps_UnusedSequence_UpdatesInPlaceAndDropsTheExtras()
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        var email = AddTemplate(ChannelConstants.Email);
        var sequence = AddSequence(TeamLead.Id);
        var first = AddStep(sequence, sms, 1, delayHours: 0);
        AddStep(sequence, email, 2, delayHours: 24);
        AddStep(sequence, sms, 3, delayHours: 72);
        context.ChangeTracker.Clear();
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.ReplaceSteps(sequence.Id, new ReplaceSequenceStepsModel
        {
            Steps = [Step(email, 5), Step(sms, 10)],
        });

        // Assert
        Assert.Equal(new[] { 1, 2 }, result.Steps.Select(x => x.StepNumber).ToArray());
        Assert.Equal(new[] { ChannelConstants.Email, ChannelConstants.Sms }, result.Steps.Select(x => x.Channel).ToArray());
        Assert.Equal(new[] { 5, 10 }, result.Steps.Select(x => x.DelayHours).ToArray());
        Assert.Equal(first.Id, result.Steps[0].SequenceStepId);
        Assert.Equal(2, await context.SequenceStep.CountAsync());
    }

    [Fact]
    public async Task ReplaceSteps_AddingSteps_AppendsTheNewOnes()
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        var sequence = AddSequence(TeamLead.Id);
        AddStep(sequence, sms, 1);
        context.ChangeTracker.Clear();
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.ReplaceSteps(sequence.Id, new ReplaceSequenceStepsModel { Steps = [Step(sms), Step(sms), Step(sms)] });

        // Assert
        Assert.Equal(3, result.Steps.Count);
    }

    [Fact]
    public async Task ReplaceSteps_WhileAProspectIsEnrolled_Throws()
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        var sequence = AddSequence(TeamLead.Id);
        AddStep(sequence, sms, 1);
        var prospect = AddProspect(RecruiterA1.Id);
        AddEnrollment(prospect.Id, sequence.Id, EnrollmentStatusConstants.Paused);
        context.ChangeTracker.Clear();
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.ReplaceSteps(sequence.Id, new ReplaceSequenceStepsModel { Steps = [Step(sms)] }));
    }

    [Fact]
    public async Task ReplaceSteps_AfterAMessageWasSent_Throws()
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        var sequence = AddSequence(TeamLead.Id);
        var step = AddStep(sequence, sms, 1);
        var prospect = AddProspect(RecruiterA1.Id);
        var enrollment = AddEnrollment(prospect.Id, sequence.Id, EnrollmentStatusConstants.Completed, currentStepNumber: 1);
        context.Message.Add(new DbEntity.Message
        {
            ProspectId = prospect.Id,
            EnrollmentId = enrollment.Id,
            SequenceStepId = step.Id,
            Channel = ChannelConstants.Sms,
            Direction = DirectionConstants.Outbound,
            Status = MessageStatusConstants.Sent,
            FromAddress = "log-only",
            ToAddress = "+14045550123",
            Body = "Hi",
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.ReplaceSteps(sequence.Id, new ReplaceSequenceStepsModel { Steps = [Step(sms)] }));
        Assert.Equal(1, await context.SequenceStep.CountAsync());
    }

    // ------------------------------------------------------------------------------------------ Get, Find

    [Fact]
    public async Task Get_List_CarriesStepAndLiveEnrollmentCountsForThePage()
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        var a = AddSequence(TeamLead.Id, name: "A");
        AddStep(a, sms, 1);
        AddStep(a, sms, 2);
        var b = AddSequence(TeamLead.Id, name: "B");
        AddStep(b, sms, 1);
        var p1 = AddProspect(RecruiterA1.Id);
        var p2 = AddProspect(RecruiterA1.Id);
        var p3 = AddProspect(RecruiterA1.Id);
        AddEnrollment(p1.Id, a.Id);
        AddEnrollment(p2.Id, a.Id, EnrollmentStatusConstants.Paused);
        AddEnrollment(p3.Id, a.Id, EnrollmentStatusConstants.Completed);
        context.ChangeTracker.Clear();
        SignInAs(Viewer.Id);

        // Act
        var result = await _sut.Get(new SequenceListQueryModel());

        // Assert
        var rowA = result.Items.Single(x => x.Name == "A");
        var rowB = result.Items.Single(x => x.Name == "B");
        Assert.Equal(2, rowA.StepCount);
        Assert.Equal(2, rowA.LiveEnrollmentCount);
        Assert.Equal(1, rowB.StepCount);
        Assert.Equal(0, rowB.LiveEnrollmentCount);
    }

    [Fact]
    public async Task Get_ActiveFilter_Narrows()
    {
        // Arrange
        AddSequence(TeamLead.Id, name: "On");
        AddSequence(TeamLead.Id, isActive: false, name: "Off");
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new SequenceListQueryModel { IsActive = false });

        // Assert
        Assert.Equal(new[] { "Off" }, result.Items.Select(x => x.Name).ToArray());
    }

    [Fact]
    public async Task Find_UnusedSequence_CanEditSteps()
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        var sequence = AddSequence(TeamLead.Id);
        AddStep(sequence, sms, 1);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(sequence.Id);

        // Assert
        Assert.True(result.CanEditSteps);
        Assert.Single(result.Steps);
    }

    [Fact]
    public async Task Find_SequenceWithARunningEnrollment_CannotEditSteps()
    {
        // Arrange
        var sms = AddTemplate(ChannelConstants.Sms);
        var sequence = AddSequence(TeamLead.Id);
        AddStep(sequence, sms, 1);
        var prospect = AddProspect(RecruiterA1.Id);
        AddEnrollment(prospect.Id, sequence.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(sequence.Id);

        // Assert
        Assert.False(result.CanEditSteps);
        Assert.Equal(1, result.LiveEnrollmentCount);
    }
}
