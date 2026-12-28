using System.Reflection;
using MediatR;
using Nullref.Common.DependencyInjection;

namespace Nullref.RecruiterCrm.WebsiteApi.ServiceInstallers;

/// <summary>
/// Registers MediatR and every request handler in the scanned assemblies — which is where the
/// handlers <c>Nullref.Analyzers.CommandQueryGenerator</c> generates from the
/// <c>[QueryMethod]</c>/<c>[CommandMethod]</c> service methods live (standards.md §14). A handler in an
/// assembly <c>InstallServicesAllAssemblies</c> is not given is silently missing, and the request
/// then fails at runtime with "Handler was not found".
/// </summary>
public class MediatRInstaller : IServiceInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
        => InstallServices(services, configuration, assemblies);

    public void InstallServices(IServiceCollection services, IConfiguration configuration, params Assembly[] assemblies)
        => services.AddMediatR(assemblies.Distinct().ToArray());
}
