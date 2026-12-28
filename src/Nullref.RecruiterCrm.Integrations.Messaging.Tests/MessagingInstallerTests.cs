using Microsoft.Extensions.Configuration;
using Nullref.RecruiterCrm.Integrations.Messaging.Email;
using Nullref.RecruiterCrm.Integrations.Messaging.Twilio;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Tests;

public class MessagingInstallerTests
{
    private static ServiceProvider Build(params (string Key, string Value)[] pairs)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(pairs.Select(p => new KeyValuePair<string, string?>(p.Key, p.Value)))
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        new MessagingInstaller().InstallServices(services, configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void ABareIMessageSender_IsTheLogOnlySender()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();

        Assert.IsType<LogOnlyMessageSender>(scope.ServiceProvider.GetRequiredService<IMessageSender>());
    }

    [Fact]
    public void Settings_AreBoundFromConfiguration_AndDefaultOff()
    {
        using var off = Build();
        using var on = Build(("Messaging:SmsEnabled", "true"));

        Assert.False(off.GetRequiredService<MessagingSettings>().SmsEnabled);
        Assert.True(on.GetRequiredService<MessagingSettings>().SmsEnabled);
        Assert.False(on.GetRequiredService<MessagingSettings>().EmailEnabled);
    }

    [Fact]
    public void TheSelector_RoutesBySwitch_WithTheRealSenders()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();
        var selector = scope.ServiceProvider.GetRequiredService<IMessageSenderSelector>();

        Assert.IsType<LogOnlyMessageSender>(selector.Select(ChannelConstants.Sms, enabled: false));
        Assert.IsType<TwilioSmsSender>(selector.Select(ChannelConstants.Sms, enabled: true));
        Assert.IsType<EmailMessageSender>(selector.Select(ChannelConstants.Email, enabled: true));
    }

    [Fact]
    public void TheSnsVerifierAndConfirmer_AreRegistered_AndTheCertificateCacheIsShared()
    {
        using var provider = Build();
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        Assert.IsType<SnsMessageVerifier>(first.ServiceProvider.GetRequiredService<ISnsMessageVerifier>());
        Assert.IsType<SnsSubscriptionConfirmer>(first.ServiceProvider.GetRequiredService<ISnsSubscriptionConfirmer>());
        Assert.Same(
            first.ServiceProvider.GetRequiredService<ISnsCertificateProvider>(),
            second.ServiceProvider.GetRequiredService<ISnsCertificateProvider>());
    }

    [Fact]
    public void TheEmailTransport_IsSes()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();

        Assert.IsType<SesEmailTransport>(scope.ServiceProvider.GetRequiredService<IEmailTransport>());
    }
}
