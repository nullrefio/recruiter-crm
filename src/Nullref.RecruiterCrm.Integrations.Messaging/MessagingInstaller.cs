using Microsoft.Extensions.Configuration;
using Nullref.RecruiterCrm.Integrations.Messaging.Email;
using Nullref.RecruiterCrm.Integrations.Messaging.Twilio;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.Integrations.Messaging;

/// <summary>
/// Registers the messaging seam. Found and run by <c>InstallServices</c> (the <c>IServiceInstaller</c> scan in
/// Nullref.Common.DependencyInjection), so the host does not list these one by one.
/// </summary>
/// <remarks>
/// <para>
/// Registered explicitly rather than with <c>[ScopedLifetime]</c>: the senders are concrete classes the selector asks for by
/// name, and the attribute registers only interfaces.
/// </para>
/// <para>
/// <b>What a bare <c>IMessageSender</c> resolves to is the log-only sender</b> (the default). Services.Core code does not
/// take <c>IMessageSender</c> at all; it takes <see cref="IMessageSenderSelector"/> and passes the kill switch.
/// </para>
/// </remarks>
public sealed class MessagingInstaller : IServiceInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration, params System.Reflection.Assembly[] assemblies)
        => InstallServices(services, configuration, new Dictionary<string, string>(), assemblies);

    public void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params System.Reflection.Assembly[] assemblies)
    {
        services.AddSingleton(MessagingSettings.FromConfiguration(configuration));

        services.AddHttpClient(TwilioSmsSender.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddHttpClient(SesEmailTransport.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30));

        // The SNS client never follows a redirect: the only addresses it may call are the SNS hosts SnsUrls accepts, and a redirect would leave them.
        services.AddHttpClient(SnsCertificateProvider.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        services.AddScoped<IEmailTransport, SesEmailTransport>();

        services.AddScoped<LogOnlyMessageSender>();
        services.AddScoped<TwilioSmsSender>();
        services.AddScoped<EmailMessageSender>();

        services.AddScoped<IMessageSender>(sp => sp.GetRequiredService<LogOnlyMessageSender>());
        services.AddScoped<IMessageSenderSelector>(sp => new MessageSenderSelector(
            sp.GetRequiredService<LogOnlyMessageSender>(),
            sp.GetRequiredService<TwilioSmsSender>(),
            sp.GetRequiredService<EmailMessageSender>()));

        // Inbound. The certificate cache is shared by every request, so that one is a singleton.
        services.AddSingleton<ISnsCertificateProvider, SnsCertificateProvider>();
        services.AddScoped<ISnsMessageVerifier, SnsMessageVerifier>();
        services.AddScoped<ISnsSubscriptionConfirmer, SnsSubscriptionConfirmer>();
    }
}
