using System.Text.Json;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.User.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.User.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.User.Services;

public class UserServiceTests : TestBase
{
    private readonly UserService _sut;

    public UserServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<UserService>(access);
    }

    private async Task<string[]> VisibleEmails(UserListQueryModel? query = null)
        => (await _sut.Get(query ?? new UserListQueryModel())).Items.Select(x => x.Email).OrderBy(x => x).ToArray();

    private string[] Emails(params DbEntity.AppUser[] users) => users.Select(x => x.Email).OrderBy(x => x).ToArray();

    [Fact]
    public async Task Get_Admin_SeesEveryUser()
    {
        // Arrange
        SignInAs(Admin.Id);
        var everyone = await context.AppUser.CountAsync();

        // Act
        var result = await _sut.Get(new UserListQueryModel());

        // Assert
        Assert.True(everyone > 1);
        Assert.Equal(everyone, result.TotalItems);
        Assert.Equal(everyone, result.Items.Count());
    }

    [Theory]
    [InlineData(UserRoleConstants.Recruiter)]
    [InlineData(UserRoleConstants.TeamLead)]
    [InlineData(UserRoleConstants.Viewer)]
    public async Task Get_NonAdmin_SeesThemselvesAndTheirOwnTeamOnly(UserRoleConstants role)
    {
        // Arrange: team A is the lead, two recruiters and the viewer; team B's recruiter and the admin are other people.
        var caller = role switch
        {
            UserRoleConstants.Recruiter => RecruiterA1,
            UserRoleConstants.TeamLead => TeamLead,
            _ => Viewer,
        };
        SignInAs(caller.Id);

        // Act
        var emails = await VisibleEmails();

        // Assert
        Assert.Equal(Emails(TeamLead, RecruiterA1, RecruiterA2, Viewer), emails);
    }

    [Fact]
    public async Task Get_CallerWithNoTeam_SeesOnlyThemselvesNotOtherUsersWithNoTeam()
    {
        // Arrange: the admin also has no team. A null team id must not match other users with a null team id.
        var loner = AddUser(UserRoleConstants.Recruiter, null, "loner@example.com");
        SignInAs(loner.Id);

        // Act
        var emails = await VisibleEmails();

        // Assert
        Assert.Equal(new[] { "loner@example.com" }, emails);
        Assert.DoesNotContain(Admin.Email, emails);
    }

    [Fact]
    public async Task Get_TeamFilterForAnotherTeam_ReturnsNothingRatherThanThatTeamsMembers()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new UserListQueryModel { TeamFilter = [TeamB.Id] });

        // Assert
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task Get_TeamFilterForOwnTeam_NarrowsToThatTeam()
    {
        // Arrange
        SignInAs(Admin.Id);

        // Act
        var emails = await VisibleEmails(new UserListQueryModel { TeamFilter = [TeamB.Id] });

        // Assert
        Assert.Equal(Emails(RecruiterB1), emails);
    }

    [Fact]
    public async Task Get_RoleFilter_NarrowsToThoseRoles()
    {
        // Arrange
        SignInAs(Admin.Id);

        // Act
        var emails = await VisibleEmails(new UserListQueryModel { RoleFilter = [UserRoleConstants.Recruiter] });

        // Assert
        Assert.Equal(Emails(RecruiterA1, RecruiterA2, RecruiterB1), emails);
    }

    [Fact]
    public async Task Get_DeactivatedTeammate_IsListedAsInactiveAndTheActiveFilterLeavesThemOut()
    {
        // Arrange
        var gone = AddUser(UserRoleConstants.Recruiter, TeamA.Id, "gone@example.com", isActive: false);
        SignInAs(RecruiterA1.Id);

        // Act
        var all = await _sut.Get(new UserListQueryModel());
        var active = await _sut.Get(new UserListQueryModel { IsActive = true });
        var inactive = await _sut.Get(new UserListQueryModel { IsActive = false });

        // Assert
        Assert.False(all.Items.Single(x => x.UserId == gone.Id).IsActive);
        Assert.DoesNotContain(active.Items, x => x.UserId == gone.Id);
        Assert.Equal(gone.Id, Assert.Single(inactive.Items).UserId);
    }

    [Fact]
    public async Task Get_Row_CarriesNameRoleAndTeam()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new UserListQueryModel());

        // Assert
        var lead = result.Items.Single(x => x.UserId == TeamLead.Id);
        Assert.Equal(TeamLead.FirstName, lead.FirstName);
        Assert.Equal(TeamLead.LastName, lead.LastName);
        Assert.Equal(TeamLead.Email, lead.Email);
        Assert.Equal(UserRoleConstants.TeamLead, lead.Role);
        Assert.Equal(TeamA.Id, lead.TeamId);
        Assert.Equal(TeamA.Name, lead.TeamName);
        Assert.True(lead.IsActive);
    }

    [Fact]
    public async Task Get_Model_NeverExposesAPasswordHash()
    {
        // Arrange
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.Get(new UserListQueryModel());
        var json = JsonSerializer.Serialize(result);

        // Assert: neither a property that could hold it nor the stored value itself.
        Assert.NotEmpty(Admin.PasswordHash);
        Assert.DoesNotContain(typeof(UserModel).GetProperties(), p => p.Name.Contains("Password", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(Admin.PasswordHash, json);
    }

    [Fact]
    public async Task Get_Anonymous_ThrowsUnauthorized()
    {
        // Act / Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Get(new UserListQueryModel()));
    }

    [Fact]
    public async Task Get_DeactivatedCaller_ThrowsForbidden()
    {
        // Arrange
        var gone = AddUser(UserRoleConstants.Recruiter, TeamA.Id, isActive: false);
        SignInAs(gone.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Get(new UserListQueryModel()));
    }
}
