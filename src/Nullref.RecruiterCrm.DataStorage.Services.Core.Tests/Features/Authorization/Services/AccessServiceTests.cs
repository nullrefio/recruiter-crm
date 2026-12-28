using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Authorization.Services;

public class AccessServiceTests : TestBase
{
    private readonly IAccessService _sut;

    public AccessServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = access;
    }

    private async Task<List<Guid>> VisibleIdsFor(DbEntity.AppUser user)
    {
        SignInAs(user.Id);
        var caller = await _sut.GetCaller();
        return await _sut.VisibleProspects(caller).AsNoTracking().Select(x => x.Id).ToListAsync();
    }

    [Fact]
    public async Task GetCaller_Anonymous_ThrowsUnauthorized()
    {
        // Arrange
        SignOut();

        // Act / Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.GetCaller());
    }

    [Fact]
    public async Task GetCaller_UserIdMatchesNoSeat_ThrowsForbidden()
    {
        // Arrange
        SignInAs(Guid.NewGuid());

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetCaller());
    }

    [Fact]
    public async Task GetCaller_DeactivatedSeat_ThrowsForbidden()
    {
        // Arrange
        var gone = AddUser(UserRoleConstants.Admin, null, isActive: false);
        SignInAs(gone.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetCaller());
    }

    [Fact]
    public async Task GetCaller_RoleChangedInTheDatabase_IsSeenOnTheNextCall()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);
        Assert.Equal(UserRoleConstants.Recruiter, (await _sut.GetCaller()).Role);
        var row = await context.AppUser.SingleAsync(x => x.Id == RecruiterA1.Id);
        row.Role = UserRoleConstants.Viewer;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        var caller = await _sut.GetCaller();

        // Assert
        Assert.Equal(UserRoleConstants.Viewer, caller.Role);
    }

    [Fact]
    public async Task Require_PermissionTheRoleLacks_ThrowsForbidden()
    {
        // Arrange
        SignInAs(Viewer.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Require(PermissionConstants.EditProspects));
    }

    [Fact]
    public async Task Require_PermissionTheRoleHolds_ReturnsTheSeat()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act
        var caller = await _sut.Require(PermissionConstants.EditProspects);

        // Assert
        Assert.Equal(RecruiterA1.Id, caller.UserId);
    }

    [Fact]
    public async Task GetPermissions_Recruiter_MatchesTheRoleMapping()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act
        var permissions = await _sut.GetPermissions();

        // Assert
        Assert.NotEmpty(permissions);
        Assert.Equal(
            RolePermissions.For(UserRoleConstants.Recruiter).OrderBy(x => (int)x),
            permissions.OrderBy(x => (int)x));
    }

    [Fact]
    public async Task VisibleProspects_Recruiter_ReturnsOnlyOwnProspects()
    {
        // Arrange
        var own = AddProspect(RecruiterA1.Id);
        AddProspect(RecruiterA2.Id);
        AddProspect(RecruiterB1.Id);
        context.ChangeTracker.Clear();

        // Act
        var visible = await VisibleIdsFor(RecruiterA1);

        // Assert
        Assert.Equal(new[] { own.Id }, visible);
    }

    [Fact]
    public async Task VisibleProspects_Viewer_IsScopedLikeARecruiterNotLikeTheTeam()
    {
        // Arrange
        var own = AddProspect(Viewer.Id);
        AddProspect(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        var visible = await VisibleIdsFor(Viewer);

        // Assert
        Assert.Equal(new[] { own.Id }, visible);
    }

    [Fact]
    public async Task VisibleProspects_TeamLead_SeesTheTeamAndOwnButNotAnotherTeam()
    {
        // Arrange
        var mine = AddProspect(TeamLead.Id);
        var a1 = AddProspect(RecruiterA1.Id);
        var a2 = AddProspect(RecruiterA2.Id);
        AddProspect(RecruiterB1.Id);
        context.ChangeTracker.Clear();

        // Act
        var visible = await VisibleIdsFor(TeamLead);

        // Assert
        Assert.Equal(new[] { mine.Id, a1.Id, a2.Id }.OrderBy(x => x), visible.OrderBy(x => x));
    }

    [Fact]
    public async Task VisibleProspects_TeamLeadWithNoTeam_SeesOnlyOwn()
    {
        // Arrange
        var loneLead = AddUser(UserRoleConstants.TeamLead, null);
        var own = AddProspect(loneLead.Id);
        AddProspect(RecruiterA1.Id);
        context.ChangeTracker.Clear();

        // Act
        var visible = await VisibleIdsFor(loneLead);

        // Assert
        Assert.Equal(new[] { own.Id }, visible);
    }

    [Fact]
    public async Task VisibleProspects_Admin_SeesEveryProspect()
    {
        // Arrange
        var ids = new[]
        {
            AddProspect(RecruiterA1.Id).Id,
            AddProspect(RecruiterB1.Id).Id,
            AddProspect(TeamLead.Id).Id,
        };
        context.ChangeTracker.Clear();

        // Act
        var visible = await VisibleIdsFor(Admin);

        // Assert
        Assert.Equal(ids.OrderBy(x => x), visible.OrderBy(x => x));
    }

    [Fact]
    public async Task LoadProspect_AnotherRecruitersProspect_IsNotFound()
    {
        // Arrange
        var theirs = AddProspect(RecruiterA2.Id);
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);
        var caller = await _sut.GetCaller();

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.LoadProspect(caller, theirs.Id));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.ReadProspect(caller, theirs.Id));
    }

    [Fact]
    public async Task LoadProspect_OwnProspect_ReturnsIt()
    {
        // Arrange
        var own = AddProspect(RecruiterA1.Id);
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);
        var caller = await _sut.GetCaller();

        // Act
        var loaded = await _sut.LoadProspect(caller, own.Id);

        // Assert
        Assert.Equal(own.Id, loaded.Id);
    }

    [Fact]
    public async Task GetRoles_NonAdmin_ThrowsForbidden()
    {
        // Arrange
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetRoles());
    }

    [Fact]
    public async Task GetRoles_Admin_ListsEveryRoleExceptUnknown()
    {
        // Arrange
        SignInAs(Admin.Id);

        // Act
        var result = await _sut.GetRoles();

        // Assert
        var expected = Enum.GetValues<UserRoleConstants>().Where(x => x != UserRoleConstants.Unknown).ToList();
        Assert.NotEmpty(expected);
        Assert.Equal(expected.OrderBy(x => (int)x), result.Items.Select(x => x.Role).OrderBy(x => (int)x));
    }
}
