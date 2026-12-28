using NodaTime;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.FollowUpTask.Services;

public class FollowUpTaskServiceTests : TestBase
{
    private readonly FollowUpTaskService _sut;

    public FollowUpTaskServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        // 03:00 UTC on 10 March 2026 is 23:00 on 9 March in New York (daylight saving began on the 8th), so "today" for a New York
        // recruiter runs from 04:00 UTC on the 9th to 04:00 UTC on the 10th, while "today" in UTC would be the 10th.
        Now = new DateTime(2026, 3, 10, 3, 0, 0, DateTimeKind.Utc);
        _sut = GetService<FollowUpTaskService>(access);
    }

    private DbEntity.FollowUpTask AddTask(
        Guid prospectId,
        Guid assignedUserId,
        DateTime due,
        bool isDone = false,
        string title = "Call back")
    {
        var task = new DbEntity.FollowUpTask
        {
            ProspectId = prospectId,
            AssignedUserId = assignedUserId,
            Title = title,
            DueTimestamp = due,
            IsDone = isDone,
            CompletedTimestamp = isDone ? due : null,
        };
        context.FollowUpTask.Add(task);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return task;
    }

    private static CreateFollowUpTaskModel NewTask(Guid? assignee = null)
        => new()
        {
            Title = "Send salary range",
            Notes = "They asked for it",
            DueTimestamp = new LocalDateTime(2026, 3, 12, 14, 0),
            AssignedUserId = assignee,
        };

    // ------------------------------------------------------------------------------------------ Create

    [Fact]
    public async Task Create_OnOwnProspect_AssignsTheCaller()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, lastName: "Alvarez");
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Create(prospect.Id, NewTask());

        // Assert
        Assert.Equal(RecruiterA1.Id, result.AssignedUserId);
        Assert.Equal("Pat Alvarez", result.ProspectName);
        Assert.False(result.IsDone);
        var stored = await context.FollowUpTask.AsNoTracking().SingleAsync();
        Assert.Equal(new DateTime(2026, 3, 12, 14, 0, 0), stored.DueTimestamp);
        Assert.Equal("They asked for it", stored.Notes);
    }

    [Fact]
    public async Task Create_Viewer_IsForbidden()
    {
        // Arrange
        var prospect = AddProspect(Viewer.Id);
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(prospect.Id, NewTask()));
    }

    [Fact]
    public async Task Create_OnAnotherTeamsProspect_IsNotFound()
    {
        // Arrange
        var prospect = AddProspect(RecruiterB1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Create(prospect.Id, NewTask()));
    }

    [Fact]
    public async Task Create_RecruiterAssigningToSomeoneElse_IsForbidden()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(prospect.Id, NewTask(RecruiterA2.Id)));
    }

    [Fact]
    public async Task Create_TeamLeadAssigningToATeammate_Works()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Create(prospect.Id, NewTask(RecruiterA2.Id));

        // Assert
        Assert.Equal(RecruiterA2.Id, result.AssignedUserId);
    }

    [Fact]
    public async Task Create_TeamLeadAssigningToAnotherTeam_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(prospect.Id, NewTask(RecruiterB1.Id)));
        Assert.Empty(await context.FollowUpTask.ToListAsync());
    }

    [Fact]
    public async Task Create_AssigningToAViewer_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(prospect.Id, NewTask(Viewer.Id)));
    }

    // ------------------------------------------------------------------------------------------ Get (views)

    [Fact]
    public async Task Get_DueToday_UsesTheCallersTimeZoneNotUtc()
    {
        // Arrange: the recruiter is in New York (the cast default).
        var prospect = AddProspect(RecruiterA1.Id);
        var dueTonight = AddTask(prospect.Id, RecruiterA1.Id, new DateTime(2026, 3, 10, 2, 0, 0, DateTimeKind.Utc), title: "tonight");    // 22:00 on the 9th in New York
        AddTask(prospect.Id, RecruiterA1.Id, new DateTime(2026, 3, 10, 5, 0, 0, DateTimeKind.Utc), title: "tomorrow in New York");      // 01:00 on the 10th in New York
        AddTask(prospect.Id, RecruiterA1.Id, new DateTime(2026, 3, 9, 3, 0, 0, DateTimeKind.Utc), title: "yesterday in New York");      // 23:00 on the 8th in New York
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new FollowUpTaskListQueryModel { View = FollowUpTaskViewConstants.DueToday });

        // Assert
        Assert.Equal(new[] { dueTonight.Id }, result.Items.Select(x => x.FollowUpTaskId).ToArray());
    }

    [Fact]
    public async Task Get_Overdue_IsOpenAndDueBeforeTheStartOfToday()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var overdue = AddTask(prospect.Id, RecruiterA1.Id, new DateTime(2026, 3, 9, 3, 0, 0, DateTimeKind.Utc), title: "overdue");
        AddTask(prospect.Id, RecruiterA1.Id, new DateTime(2026, 3, 8, 3, 0, 0, DateTimeKind.Utc), isDone: true, title: "overdue but done");
        AddTask(prospect.Id, RecruiterA1.Id, new DateTime(2026, 3, 10, 2, 0, 0, DateTimeKind.Utc), title: "due today");
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new FollowUpTaskListQueryModel { View = FollowUpTaskViewConstants.Overdue });

        // Assert
        Assert.Equal(new[] { overdue.Id }, result.Items.Select(x => x.FollowUpTaskId).ToArray());
    }

    [Fact]
    public async Task Get_Done_ReturnsOnlyCompletedTasks()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var done = AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(-2), isDone: true);
        AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(1));
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new FollowUpTaskListQueryModel { View = FollowUpTaskViewConstants.Done });

        // Assert
        Assert.Equal(new[] { done.Id }, result.Items.Select(x => x.FollowUpTaskId).ToArray());
    }

    [Fact]
    public async Task Get_OpenIsTheDefault_AndOrdersByDueDate()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var later = AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(3));
        var sooner = AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(1));
        AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(2), isDone: true);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new FollowUpTaskListQueryModel());

        // Assert
        Assert.Equal(new[] { sooner.Id, later.Id }, result.Items.Select(x => x.FollowUpTaskId).ToArray());
    }

    [Fact]
    public async Task Get_WithNoFilters_IsTheCallersOwnAssignmentsOnly()
    {
        // Arrange: the lead assigned a task on A1's prospect to A2.
        var prospect = AddProspect(RecruiterA1.Id);
        var mine = AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(1));
        AddTask(prospect.Id, RecruiterA2.Id, Now.AddDays(1));
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new FollowUpTaskListQueryModel());

        // Assert
        Assert.Equal(new[] { mine.Id }, result.Items.Select(x => x.FollowUpTaskId).ToArray());
    }

    [Fact]
    public async Task Get_ForAProspect_ReturnsEveryAssigneesTaskOnIt()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(1));
        AddTask(prospect.Id, RecruiterA2.Id, Now.AddDays(2));
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new FollowUpTaskListQueryModel { ProspectId = prospect.Id });

        // Assert
        Assert.Equal(2, result.TotalItems);
    }

    [Fact]
    public async Task Get_AnotherRecruitersProspect_ReturnsNothingEvenWhenFilteredToIt()
    {
        // Arrange
        var theirs = AddProspect(RecruiterA2.Id);
        AddTask(theirs.Id, RecruiterA2.Id, Now.AddDays(1));
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new FollowUpTaskListQueryModel { ProspectId = theirs.Id, AssignedUserId = RecruiterA2.Id });

        // Assert
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task Get_TeamLead_SeesATeammatesTaskForThatAssignee()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var task = AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(1));
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Get(new FollowUpTaskListQueryModel { AssignedUserId = RecruiterA1.Id });

        // Assert
        Assert.Equal(new[] { task.Id }, result.Items.Select(x => x.FollowUpTaskId).ToArray());
    }

    [Fact]
    public async Task Find_TaskOnAnotherTeamsProspect_IsNotFound()
    {
        // Arrange
        var theirs = AddProspect(RecruiterB1.Id);
        var task = AddTask(theirs.Id, RecruiterB1.Id, Now.AddDays(1));
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Get(task.Id));
    }

    // ------------------------------------------------------------------------------------------ GetSummary

    [Fact]
    public async Task GetSummary_CountsTheCallersOpenTasksByDay()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        AddTask(prospect.Id, RecruiterA1.Id, new DateTime(2026, 3, 9, 3, 0, 0, DateTimeKind.Utc));    // overdue
        AddTask(prospect.Id, RecruiterA1.Id, new DateTime(2026, 3, 10, 2, 0, 0, DateTimeKind.Utc));   // due today
        AddTask(prospect.Id, RecruiterA1.Id, new DateTime(2026, 3, 14, 2, 0, 0, DateTimeKind.Utc));   // later
        AddTask(prospect.Id, RecruiterA1.Id, new DateTime(2026, 3, 9, 3, 0, 0, DateTimeKind.Utc), isDone: true);
        AddTask(prospect.Id, RecruiterA2.Id, new DateTime(2026, 3, 9, 3, 0, 0, DateTimeKind.Utc));    // someone else's
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.GetSummary();

        // Assert
        Assert.Equal(3, result.Open);
        Assert.Equal(1, result.DueToday);
        Assert.Equal(1, result.Overdue);
    }

    // ------------------------------------------------------------------------------------------ Update, Complete, Reopen

    [Fact]
    public async Task Complete_OpenTask_StampsWhoAndWhen()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var task = AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(1));
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Complete(task.Id);

        // Assert
        Assert.True(result.IsDone);
        Assert.Equal(RecruiterA1.Id, result.CompletedByUserId);
        var stored = await context.FollowUpTask.AsNoTracking().SingleAsync();
        Assert.Equal(Now, stored.CompletedTimestamp);
    }

    [Fact]
    public async Task Complete_AlreadyDone_KeepsTheOriginalCompletion()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var task = AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(-1), isDone: true);
        SignInAs(RecruiterA1.Id);

        // Act
        await _sut.Complete(task.Id);

        // Assert
        var stored = await context.FollowUpTask.AsNoTracking().SingleAsync();
        Assert.Equal(Now.AddDays(-1), stored.CompletedTimestamp);
        Assert.Null(stored.CompletedByUserId);
    }

    [Fact]
    public async Task Reopen_DoneTask_ClearsTheCompletion()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var task = AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(-1), isDone: true);
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Reopen(task.Id);

        // Assert
        Assert.False(result.IsDone);
        Assert.Null(result.CompletedTimestamp);
    }

    [Fact]
    public async Task Update_OpenTask_ChangesTheFields()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var task = AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(1));
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Update(task.Id, new UpdateFollowUpTaskModel
        {
            Title = "Send contract",
            DueTimestamp = new LocalDateTime(2026, 3, 20, 9, 0),
        });

        // Assert
        Assert.Equal("Send contract", result.Title);
        Assert.Equal(RecruiterA1.Id, result.AssignedUserId);
    }

    [Fact]
    public async Task Update_DoneTask_Throws()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var task = AddTask(prospect.Id, RecruiterA1.Id, Now.AddDays(-1), isDone: true);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Update(task.Id, new UpdateFollowUpTaskModel
        {
            Title = "Too late",
            DueTimestamp = new LocalDateTime(2026, 3, 20, 9, 0),
        }));
    }

    [Fact]
    public async Task Complete_Viewer_IsForbidden()
    {
        // Arrange
        var prospect = AddProspect(Viewer.Id);
        var task = AddTask(prospect.Id, Viewer.Id, Now.AddDays(1));
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Complete(task.Id));
    }
}
