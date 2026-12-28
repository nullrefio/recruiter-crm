using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Auth.Services;

public class AuthServiceTests : TestBase
{
    private readonly AuthService _sut;

    public AuthServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<AuthService>(tokenService);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsTokenForThatUser()
    {
        // Arrange
        var model = new LoginModel { Email = RecruiterA1.Email, Password = TestPassword };

        // Act
        var result = await _sut.Login(model);

        // Assert
        Assert.Equal(RecruiterA1.Id, result.UserId);
        Assert.Equal(UserRoleConstants.Recruiter, result.Role);
        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
    }

    [Fact]
    public async Task Login_EmailInDifferentCase_StillSucceeds()
    {
        // Arrange
        var model = new LoginModel { Email = "  RECRUITER.A1@Example.COM ", Password = TestPassword };

        // Act
        var result = await _sut.Login(model);

        // Assert
        Assert.Equal(RecruiterA1.Id, result.UserId);
    }

    [Fact]
    public async Task Login_ValidCredentials_StampsLastLoginFromTheClock()
    {
        // Arrange
        Now = new DateTime(2026, 5, 4, 9, 30, 0, DateTimeKind.Utc);

        // Act
        await _sut.Login(new LoginModel { Email = RecruiterA1.Email, Password = TestPassword });

        // Assert
        context.ChangeTracker.Clear();
        var stored = await context.AppUser.AsNoTracking().SingleAsync(x => x.Id == RecruiterA1.Id);
        Assert.Equal(Now, stored.LastLoginTimestamp);
    }

    [Fact]
    public async Task Login_WrongPassword_ThrowsUnauthorized()
    {
        // Arrange
        var model = new LoginModel { Email = RecruiterA1.Email, Password = "Wrong-password-1" };

        // Act / Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Login(model));
    }

    [Fact]
    public async Task Login_UnknownEmail_ThrowsTheSameUnauthorized()
    {
        // Arrange
        var model = new LoginModel { Email = "nobody@example.com", Password = TestPassword };

        // Act / Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Login(model));
    }

    [Fact]
    public async Task Login_DeactivatedUserWithCorrectPassword_ThrowsUnauthorized()
    {
        // Arrange
        var gone = AddUser(UserRoleConstants.Recruiter, TeamA.Id, "gone@example.com", isActive: false);
        context.ChangeTracker.Clear();

        // Act / Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Login(new LoginModel { Email = gone.Email, Password = TestPassword }));
    }

    [Fact]
    public async Task Login_MissingPassword_ThrowsValidation()
    {
        // Arrange
        var model = new LoginModel { Email = RecruiterA1.Email, Password = string.Empty };

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Login(model));
    }

    [Fact]
    public async Task GetProfile_SignedIn_ReturnsRoleTeamAndThePermissionsOfTheRole()
    {
        // Arrange
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.GetProfile();

        // Assert
        Assert.Equal(TeamLead.Id, result.UserId);
        Assert.Equal(UserRoleConstants.TeamLead, result.Role);
        Assert.Equal(TeamA.Name, result.TeamName);
        Assert.Contains(PermissionConstants.ViewTeamProspects, result.Permissions);
        Assert.DoesNotContain(PermissionConstants.ManageUsers, result.Permissions);
    }

    [Fact]
    public async Task GetProfile_Anonymous_ThrowsUnauthorized()
    {
        // Arrange
        SignOut();

        // Act / Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.GetProfile());
    }

    [Fact]
    public async Task ChangePassword_CorrectCurrentPassword_AllowsLoginWithTheNewOneOnly()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);
        const string newPassword = "Another-password-2";

        // Act
        await _sut.ChangePassword(new ChangePasswordModel { CurrentPassword = TestPassword, NewPassword = newPassword });
        context.ChangeTracker.Clear();

        // Assert
        var login = await _sut.Login(new LoginModel { Email = RecruiterA1.Email, Password = newPassword });
        Assert.Equal(RecruiterA1.Id, login.UserId);
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Login(new LoginModel { Email = RecruiterA1.Email, Password = TestPassword }));
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_ThrowsValidationAndKeepsThePassword()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.ChangePassword(
            new ChangePasswordModel { CurrentPassword = "Wrong-password-1", NewPassword = "Another-password-2" }));
        context.ChangeTracker.Clear();
        var login = await _sut.Login(new LoginModel { Email = RecruiterA1.Email, Password = TestPassword });
        Assert.Equal(RecruiterA1.Id, login.UserId);
    }

    [Fact]
    public async Task ChangePassword_NewPasswordBelowPolicy_ThrowsValidation()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.ChangePassword(
            new ChangePasswordModel { CurrentPassword = TestPassword, NewPassword = "short1" }));
    }

    [Fact]
    public async Task ChangePassword_Anonymous_ThrowsUnauthorized()
    {
        // Arrange
        SignOut();

        // Act / Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.ChangePassword(
            new ChangePasswordModel { CurrentPassword = TestPassword, NewPassword = "Another-password-2" }));
    }
}
