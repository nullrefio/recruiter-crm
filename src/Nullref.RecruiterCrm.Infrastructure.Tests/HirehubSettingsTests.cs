namespace Nullref.RecruiterCrm.Infrastructure.Tests;

public class HirehubSettingsTests
{
    [Fact]
    public void ADefaultInstance_IsOff()
    {
        Assert.False(new HirehubSettings().Enabled);
        Assert.False(new HirehubSettings().IsConfigured);
    }

    [Theory]
    [InlineData(true, "hh_token", "https://integration.hirehub.cc", true)]
    [InlineData(false, "hh_token", "https://integration.hirehub.cc", false)]
    [InlineData(true, "", "https://integration.hirehub.cc", false)]
    [InlineData(true, "   ", "https://integration.hirehub.cc", false)]
    [InlineData(true, "hh_token", "not a url", false)]
    public void IsConfigured_NeedsTheSwitchATokenAndAUrl(bool enabled, string token, string baseUrl, bool expected)
    {
        var settings = new HirehubSettings { Enabled = enabled, ApiToken = token, BaseUrl = baseUrl };

        Assert.Equal(expected, settings.IsConfigured);
    }

    [Fact]
    public void TheNumbers_AreClamped()
    {
        var settings = new HirehubSettings { SyncBatchSize = 5000, SyncIntervalMinutes = 0, MaxAttempts = 0, RetryDelayMinutes = -4 };

        Assert.Equal(HirehubSettings.MaxBatchSize, settings.EffectiveBatchSize);
        Assert.Equal(1, settings.EffectiveIntervalMinutes);
        Assert.Equal(1, settings.EffectiveMaxAttempts);
        Assert.Equal(0, settings.EffectiveRetryDelayMinutes);
        Assert.Equal(1, new HirehubSettings { SyncBatchSize = -3 }.EffectiveBatchSize);
    }
}
