namespace Nullref.RecruiterCrm.WebsiteApi.ServiceInstallers;

/// <summary>
/// Removes the second copy of every registration this product's assemblies got from <c>InstallServicesAllAssemblies</c>.
/// </summary>
/// <remarks>
/// <c>Nullref.Common.DependencyInjection</c> runs its <c>ServiceRegistrationInstaller</c> twice (once from its scan of installers,
/// once by name), so every <c>[ScopedLifetime]</c> and <c>[SingletonLifetime]</c> class is registered twice. A single resolve does
/// not notice; <c>IEnumerable&lt;IRecurringJob&gt;</c> did, and each job ran twice, sending every due message twice. Delete this
/// once the package registers each class once.
/// </remarks>
public static class DuplicateRegistrations
{
    public static IServiceCollection RemoveDuplicateRegistrations(this IServiceCollection services)
    {
        var seen = new HashSet<(Type, Type, ServiceLifetime)>();

        for (var i = 0; i < services.Count; i++)
        {
            var descriptor = services[i];
            if (descriptor.IsKeyedService || descriptor.ImplementationType is not { } implementation)
                continue;
            if (implementation.Assembly.GetName().Name?.StartsWith("Nullref.RecruiterCrm.", StringComparison.Ordinal) != true)
                continue;

            if (!seen.Add((descriptor.ServiceType, implementation, descriptor.Lifetime)))
                services.RemoveAt(i--);
        }

        return services;
    }
}
