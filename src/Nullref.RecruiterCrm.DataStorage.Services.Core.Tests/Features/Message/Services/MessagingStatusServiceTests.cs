using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Message.Services;

public class MessagingStatusServiceTests : TestBase
{
    private readonly MessagingSettings _settings = new();

    public MessagingStatusServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
    }

    private MessagingStatusService Sut() => GetService<MessagingStatusService>(access, _settings);

    [Fact]
    public async Task GetStatus_DefaultsToBothSwitchesOffAndSaysNothingIsSent()
    {
        // Arrange
        SignInAs(Viewer.Id);

        // Act
        var status = await Sut().GetStatus();

        // Assert
        Assert.False(status.SmsEnabled);
        Assert.False(status.EmailEnabled);
        Assert.Equal("Log only", status.SmsProvider);
        Assert.Equal("Log only", status.EmailProvider);
        Assert.Contains("nothing is sent", status.Notice);
    }

    [Fact]
    public async Task GetStatus_ReportsEachSwitchSeparately()
    {
        // Arrange
        _settings.SmsEnabled = true;
        SignInAs(RecruiterA1.Id);

        // Act
        var status = await Sut().GetStatus();

        // Assert
        Assert.True(status.SmsEnabled);
        Assert.False(status.EmailEnabled);
        Assert.Equal("Twilio", status.SmsProvider);
        Assert.Equal("Log only", status.EmailProvider);
        Assert.Contains("Text messages are being sent", status.Notice);
    }

    [Fact]
    public async Task GetStatus_ReportsWhetherEachProviderIsSetUp_WithoutRevealingAnySecret()
    {
        // Arrange
        _settings.Twilio.AccountSid = "AC123";
        _settings.Twilio.AuthToken = "super-secret-token";
        _settings.Twilio.FromNumber = "+14045550100";
        _settings.PostalAddress = "100 Main Street";
        SignInAs(Admin.Id);

        // Act
        var status = await Sut().GetStatus();

        // Assert
        Assert.True(status.SmsProviderConfigured);
        Assert.False(status.EmailProviderConfigured);
        Assert.False(status.UnsubscribeConfigured);
        Assert.True(status.PostalAddressConfigured);

        var json = System.Text.Json.JsonSerializer.Serialize(status);
        Assert.DoesNotContain("super-secret-token", json);
        Assert.DoesNotContain("AC123", json);
        Assert.DoesNotContain("100 Main Street", json);
    }

    [Fact]
    public async Task GetStatus_Anonymous_IsUnauthorized()
    {
        SignOut();

        await Assert.ThrowsAsync<UnauthorizedException>(() => Sut().GetStatus());
    }
}
