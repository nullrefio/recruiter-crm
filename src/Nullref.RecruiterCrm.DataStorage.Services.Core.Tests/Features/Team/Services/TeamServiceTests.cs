using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Team.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Team.Services;

public class TeamServiceTests : TestBase
{
    private readonly TeamService _sut;

    public TeamServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<TeamService>(access);
    }

    [Fact]
    public async Task Get_Admin_SeesEveryTeamIncludingInactiveOnes()
    {
        // Arrange
        var closed = AddTeam("Closed team");
        closed.IsActive = false;
        await context.SaveChangesAsync();
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.Get();

        // Assert
        Assert.Contains(result.Items, x => x.TeamId == TeamA.Id);
        Assert.Contains(result.Items, x => x.TeamId == TeamB.Id);
        Assert.False(result.Items.Single(x => x.TeamId == closed.Id).IsActive);
    }

    [Theory]
    [InlineData(UserRoleConstants.Recruiter)]
    [InlineData(UserRoleConstants.TeamLead)]
    [InlineData(UserRoleConstants.Viewer)]
    public async Task Get_NonAdmin_SeesOnlyTheirOwnTeam(UserRoleConstants role)
    {
        // Arrange
        var caller = role switch
        {
            UserRoleConstants.Recruiter => RecruiterA1,
            UserRoleConstants.TeamLead => TeamLead,
            _ => Viewer,
        };
        SignInAs(caller.Id);

        // Act
        var result = await _sut.Get();

        // Assert
        Assert.Equal(TeamA.Id, Assert.Single(result.Items).TeamId);
    }

    [Fact]
    public async Task Get_CallerWithNoTeam_SeesNoTeams()
    {
        // Arrange
        var loner = AddUser(UserRoleConstants.Recruiter, null);
        SignInAs(loner.Id);

        // Act
        var result = await _sut.Get();

        // Assert
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task Get_Team_CarriesTheLeadsNameAndTheActiveMemberCount()
    {
        // Arrange: team A has a lead, two recruiters and a viewer; a fifth, deactivated member does not count.
        TeamA.LeadUserId = TeamLead.Id;
        context.Team.Update(TeamA);   // the fixture's rows are untracked after its ChangeTracker.Clear()
        await context.SaveChangesAsync();
        AddUser(UserRoleConstants.Recruiter, TeamA.Id, isActive: false);
        var activeMembers = await context.AppUser.CountAsync(x => x.TeamId == TeamA.Id && x.IsActive);
        SignInAs(RecruiterA1.Id);

        // Act
        var team = Assert.Single((await _sut.Get()).Items);

        // Assert
        Assert.True(activeMembers > 1);
        Assert.Equal(activeMembers, team.MemberCount);
        Assert.Equal(TeamLead.Id, team.LeadUserId);
        Assert.Equal($"{TeamLead.FirstName} {TeamLead.LastName}", team.LeadName);
        Assert.Equal(TeamA.Name, team.Name);
    }

    [Fact]
    public async Task Get_TeamWithoutALead_HasNoLeadName()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act
        var team = Assert.Single((await _sut.Get()).Items);

        // Assert
        Assert.Null(team.LeadUserId);
        Assert.Null(team.LeadName);
    }

    [Fact]
    public async Task Get_Anonymous_ThrowsUnauthorized()
    {
        // Act / Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Get());
    }

    [Fact]
    public async Task Get_DeactivatedCaller_ThrowsForbidden()
    {
        // Arrange
        var gone = AddUser(UserRoleConstants.Recruiter, TeamA.Id, isActive: false);
        SignInAs(gone.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Get());
    }
}
