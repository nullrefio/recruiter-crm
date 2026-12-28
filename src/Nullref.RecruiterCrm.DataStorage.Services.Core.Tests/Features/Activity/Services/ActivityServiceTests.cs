using NodaTime;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Activity.Services;

public class ActivityServiceTests : TestBase
{
    private readonly ActivityService _sut;

    public ActivityServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        Now = new DateTime(2026, 3, 10, 17, 0, 0, DateTimeKind.Utc);
        _sut = GetService<ActivityService>(access);
    }

    private static LogActivityModel Call(DirectionConstants direction = DirectionConstants.Outbound)
        => new()
        {
            Type = ActivityTypeConstants.Call,
            Direction = direction,
            Subject = "Intro call",
            Outcome = "Left voicemail",
            DurationSeconds = 90,
        };

    private DbEntity.Activity AddActivity(
        Guid prospectId,
        DateTime occurred,
        ActivityTypeConstants type = ActivityTypeConstants.Note,
        Guid? loggedBy = null,
        Guid? messageId = null)
    {
        var activity = new DbEntity.Activity
        {
            ProspectId = prospectId,
            Type = type,
            Direction = DirectionConstants.Unknown,
            Body = "Spoke about locum shifts",
            OccurredTimestamp = occurred,
            LoggedByUserId = loggedBy,
            MessageId = messageId,
        };
        context.Activity.Add(activity);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return activity;
    }

    // ------------------------------------------------------------------------------------------ Log

    [Fact]
    public async Task Log_CallWithDirection_StoresItAndStampsTheRecruiter()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Log(prospect.Id, Call());

        // Assert
        Assert.Equal(ActivityTypeConstants.Call, result.Type);
        Assert.Equal(DirectionConstants.Outbound, result.Direction);
        Assert.Equal(RecruiterA1.Id, result.LoggedByUserId);
        Assert.Equal($"{RecruiterA1.FirstName} {RecruiterA1.LastName}", result.LoggedByName);
        var stored = await context.Activity.AsNoTracking().SingleAsync();
        Assert.Equal(Now, stored.OccurredTimestamp);
        Assert.Equal(90, stored.DurationSeconds);
        Assert.Null(stored.MessageId);
    }

    [Fact]
    public async Task Log_NoteWithAnEarlierTime_UsesTheGivenTime()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        var earlier = new LocalDateTime(2026, 3, 9, 15, 30);

        // Act
        await _sut.Log(prospect.Id, new LogActivityModel
        {
            Type = ActivityTypeConstants.Note,
            Direction = DirectionConstants.Unknown,
            Body = "Met at the conference.",
            OccurredTimestamp = earlier,
        });

        // Assert
        var stored = await context.Activity.AsNoTracking().SingleAsync();
        Assert.Equal(new DateTime(2026, 3, 9, 15, 30, 0), stored.OccurredTimestamp);
    }

    [Theory]
    [InlineData(ActivityTypeConstants.Email)]
    [InlineData(ActivityTypeConstants.Text)]
    [InlineData(ActivityTypeConstants.Unknown)]
    public async Task Log_TypeThatOnlyTheSystemWrites_Throws(ActivityTypeConstants type)
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        var model = Call();
        model.Type = type;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Log(prospect.Id, model));
        Assert.Empty(await context.Activity.ToListAsync());
    }

    [Fact]
    public async Task Log_CallWithoutADirection_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Log(prospect.Id, Call(DirectionConstants.Unknown)));
    }

    [Fact]
    public async Task Log_NoteWithADirection_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Log(prospect.Id, new LogActivityModel
        {
            Type = ActivityTypeConstants.Note,
            Direction = DirectionConstants.Outbound,
            Body = "x",
        }));
    }

    [Fact]
    public async Task Log_NothingSaid_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Log(prospect.Id, new LogActivityModel
        {
            Type = ActivityTypeConstants.Meeting,
            Direction = DirectionConstants.Unknown,
        }));
    }

    [Fact]
    public async Task Log_TimeInTheFuture_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);
        var model = Call();
        model.OccurredTimestamp = new LocalDateTime(2026, 3, 11, 9, 0);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Log(prospect.Id, model));
        Assert.Empty(await context.Activity.ToListAsync());
    }

    [Fact]
    public async Task Log_Viewer_IsForbidden()
    {
        // Arrange
        var prospect = AddProspect(Viewer.Id);
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Log(prospect.Id, Call()));
    }

    [Fact]
    public async Task Log_AnotherRecruitersProspect_IsNotFound()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA2.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Log(prospect.Id, Call()));
    }

    [Fact]
    public async Task Log_TeamLeadOnATeammatesProspect_IsAllowed()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Log(prospect.Id, Call());

        // Assert
        Assert.Equal(TeamLead.Id, result.LoggedByUserId);
    }

    // ------------------------------------------------------------------------------------------ Get

    [Fact]
    public async Task Get_Timeline_IsNewestFirstWithTheLoggersName()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddActivity(prospect.Id, Now.AddDays(-3), loggedBy: RecruiterA1.Id);
        AddActivity(prospect.Id, Now.AddDays(-1), loggedBy: null);
        AddActivity(prospect.Id, Now.AddDays(-2), loggedBy: RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(prospect.Id, new ActivityListQueryModel());

        // Assert
        Assert.Equal(3, result.TotalItems);
        Assert.Equal(
            new[] { Now.AddDays(-1), Now.AddDays(-2), Now.AddDays(-3) },
            result.Items.Select(x => x.OccurredTimestamp.ToDateTimeUnspecified()).ToArray());
        Assert.Null(result.Items[0].LoggedByName);
        Assert.Equal($"{RecruiterA1.FirstName} {RecruiterA1.LastName}", result.Items[1].LoggedByName);
    }

    [Fact]
    public async Task Get_TypeFilter_NarrowsTheTimeline()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddActivity(prospect.Id, Now.AddDays(-1), ActivityTypeConstants.Note, RecruiterA1.Id);
        AddActivity(prospect.Id, Now.AddDays(-2), ActivityTypeConstants.Call, RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(prospect.Id, new ActivityListQueryModel { TypeFilter = [ActivityTypeConstants.Call] });

        // Assert
        Assert.Single(result.Items);
        Assert.Equal(ActivityTypeConstants.Call, result.Items[0].Type);
    }

    [Fact]
    public async Task Get_ForAnotherTeamsProspect_IsNotFound()
    {
        // Arrange
        var prospect = AddProspect(RecruiterB1.Id);
        AddActivity(prospect.Id, Now.AddDays(-1));
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Get(prospect.Id, new ActivityListQueryModel()));
    }

    [Fact]
    public async Task Get_ViewerOnTheirOwnScope_CanRead()
    {
        // Arrange
        var prospect = AddProspect(Viewer.Id);
        AddActivity(prospect.Id, Now.AddDays(-1));
        SignInAs(Viewer.Id);

        // Act
        var result = await _sut.Get(prospect.Id, new ActivityListQueryModel());

        // Assert
        Assert.Single(result.Items);
    }

    // ------------------------------------------------------------------------------------------ CorrectNote

    [Fact]
    public async Task CorrectNote_NoteAPersonLogged_ChangesTheText()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var note = AddActivity(prospect.Id, Now.AddDays(-1), ActivityTypeConstants.Note, RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.CorrectNote(prospect.Id, note.Id, new CorrectNoteModel { Body = "Corrected text." });

        // Assert
        Assert.Equal("Corrected text.", result.Body);
        var stored = await context.Activity.AsNoTracking().SingleAsync();
        Assert.Equal("Corrected text.", stored.Body);
    }

    [Fact]
    public async Task CorrectNote_ACall_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var call = AddActivity(prospect.Id, Now.AddDays(-1), ActivityTypeConstants.Call, RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.CorrectNote(prospect.Id, call.Id, new CorrectNoteModel { Body = "x" }));
    }

    [Fact]
    public async Task CorrectNote_ASystemWrittenActivity_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var system = AddActivity(prospect.Id, Now.AddDays(-1), ActivityTypeConstants.Note, loggedBy: null);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.CorrectNote(prospect.Id, system.Id, new CorrectNoteModel { Body = "x" }));
    }

    [Fact]
    public async Task CorrectNote_ActivityOfAnotherProspect_IsNotFound()
    {
        // Arrange
        var mine = AddProspect(RecruiterA1.Id);
        var other = AddProspect(RecruiterA1.Id);
        var note = AddActivity(other.Id, Now.AddDays(-1), ActivityTypeConstants.Note, RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.CorrectNote(mine.Id, note.Id, new CorrectNoteModel { Body = "x" }));
    }
}
