using Nullref.RecruiterCrm.Integrations.Hirehub.Services;

namespace Nullref.RecruiterCrm.Integrations.Hirehub.ServiceInstallers;

/// <summary>
/// Binds the <c>Hirehub</c> section to <see cref="HirehubSettings"/> and registers the generated <see cref="IHireHubIntegrationClient"/>
/// behind <c>IHttpClientFactory</c>. Found by <c>InstallServices</c> once the host includes this assembly; the gateway and the sync
/// service are <c>[ScopedLifetime]</c> and registered by the same call. Off by default: <c>Hirehub:Enabled</c> is false.
/// </summary>
public sealed class HirehubInstaller : IServiceInstaller
{
    public void InstallServices(
        IServiceCollection services,
        IConfiguration configuration,
        Dictionary<string, string> bag,
        params Assembly[] assemblies)
        => InstallServices(services, configuration, assemblies);

    public void InstallServices(IServiceCollection services, IConfiguration configuration, params Assembly[] assemblies)
    {
        var settings = configuration.GetSection("Hirehub").Get<HirehubSettings>() ?? new HirehubSettings();
        services.AddSingleton(settings);

        services.AddHttpClient(HirehubClientFactory.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(60));
        services.AddSingleton<IHirehubClientFactory, HirehubClientFactory>();

        // Scoped, so a run built after the settings change uses the new token.
        services.AddScoped(sp => sp.GetRequiredService<IHirehubClientFactory>().Create());
    }
}
