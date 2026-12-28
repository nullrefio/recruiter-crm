using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Setup.Services;

public class SetupServiceTests : TestBase
{
    private readonly SetupService _sut;

    public SetupServiceTests(ITestOutputHelper outputHelper) : base(outputHelper, seedCast: false)
    {
        _sut = GetService<SetupService>();
    }

    private static SeedFirstAdminModel ValidModel() => new()
    {
        FirstName = "First",
        LastName = "Admin",
        Email = "First.Admin@Example.com",
        Password = TestPassword,
    };

    [Fact]
    public async Task SeedFirstAdmin_NoUsers_CreatesAnActiveAdminWhoCanSignIn()
    {
        // Act
        var seeded = await _sut.SeedFirstAdmin(ValidModel());

        // Assert
        context.ChangeTracker.Clear();
        var stored = await context.AppUser.AsNoTracking().SingleAsync();
        Assert.Equal(seeded.UserId, stored.Id);
        Assert.Equal(UserRoleConstants.Admin, stored.Role);
        Assert.True(stored.IsActive);
        Assert.Equal("first.admin@example.com", stored.Email);
        Assert.NotEqual(TestPassword, stored.PasswordHash);

        var login = await GetService<AuthService>(tokenService)
            .Login(new LoginModel { Email = "first.admin@example.com", Password = TestPassword });
        Assert.Equal(seeded.UserId, login.UserId);
    }

    [Fact]
    public async Task SeedFirstAdmin_AnyUserExists_ThrowsAndAddsNothing()
    {
        // Arrange
        AddUser(UserRoleConstants.Recruiter, null, "existing@example.com");
        context.ChangeTracker.Clear();

        // Act / Assert
        await Assert.ThrowsAsync<EntityExistsException>(() => _sut.SeedFirstAdmin(ValidModel()));
        Assert.Equal(1, await context.AppUser.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task SeedFirstAdmin_CalledTwice_SecondCallThrows()
    {
        // Arrange
        await _sut.SeedFirstAdmin(ValidModel());
        context.ChangeTracker.Clear();
        var second = ValidModel();
        second.Email = "second.admin@example.com";

        // Act / Assert
        await Assert.ThrowsAsync<EntityExistsException>(() => _sut.SeedFirstAdmin(second));
        Assert.Equal(1, await context.AppUser.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task SeedFirstAdmin_PasswordBelowPolicy_ThrowsValidationAndAddsNothing()
    {
        // Arrange
        var model = ValidModel();
        model.Password = "short1";

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.SeedFirstAdmin(model));
        Assert.Equal(0, await context.AppUser.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task SeedFirstAdmin_UnknownTimeZone_ThrowsValidation()
    {
        // Arrange
        var model = ValidModel();
        model.TimeZoneId = "Mars/Olympus_Mons";

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.SeedFirstAdmin(model));
    }
}
