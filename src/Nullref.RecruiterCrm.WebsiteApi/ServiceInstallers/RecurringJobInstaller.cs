using Nullref.Common.DependencyInjection;
using Nullref.RecruiterCrm.WebsiteApi.HostedServices;

namespace Nullref.RecruiterCrm.WebsiteApi.ServiceInstallers;

/// <summary>
/// Adds the <see cref="RecurringJobWorker"/> to the host. Found by <c>InstallServices</c> (the <c>IServiceInstaller</c> scan),
/// which the real <c>Program</c> calls; the placeholder host does not, so nothing runs until then.
/// </summary>
public sealed class RecurringJobInstaller : IServiceInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration, params System.Reflection.Assembly[] assemblies)
        => InstallServices(services, configuration, new Dictionary<string, string>(), assemblies);

    public void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params System.Reflection.Assembly[] assemblies)
    {
        services.AddHostedService<RecurringJobWorker>();
    }
}
