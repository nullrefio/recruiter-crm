using System.Reflection;
using Nullref.Common.DependencyInjection;
using Nullref.Common.SwaggerConfiguration;

namespace Nullref.RecruiterCrm.WebsiteApi.ServiceInstallers;

public class SwaggerInstaller : IServiceInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
        => InstallServices(services, configuration, assemblies);

    public void InstallServices(IServiceCollection services, IConfiguration configuration, params Assembly[] assemblies)
    {
        // AssumeDefaultVersionWhenUnspecified: every API route carries its version in the path ({version:apiVersion}), so this
        // changes nothing for them. It exists for the one controller outside /api, /unsubscribe/{token}, whose link is printed
        // in emails and cannot carry a version. Without it that route would answer 400 "version unspecified".
        services.AddApiVersioning(options =>
        {
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.DefaultApiVersion = new Microsoft.AspNetCore.Mvc.ApiVersion(1, 0);
        });
        services.AddVersionedApiExplorer(options =>
        {
            options.GroupNameFormat = "'v'VVV";
            options.SubstituteApiVersionInUrl = true;
        });

        services.Configure(new SwaggerInfo
        {
            Company = "Nullref",
            Title = "Recruiter CRM API",
            Description = "REST API for the Recruiter CRM proof of concept: sourcing, prospects, consent, sequences, the outbox and the hand-off to HireHub. By default no message is actually sent.",
            ContactUrl = "https://www.nullref.io",
            CompanyUrl = "https://www.nullref.io",
            Email = "cdavis@nullref.io",
            TermsUrl = "https://www.nullref.io",
            AllowAuthorization = true,
            ApiVersion = "v1",
            AppVersion = AppVersionInfo.AssemblyInfoVersion,
            EnableAnnotationsForInheritance = true,
            EnableAnnotationsForPolymorphism = true,
        });
    }

    internal static class AppVersionInfo
    {
        public static string AssemblyInfoVersion =>
            GetAssemblyAttribute<AssemblyInformationalVersionAttribute>()
            .InformationalVersion?.Split('+').First() ?? "0";

        private static T GetAssemblyAttribute<T>() where T : Attribute =>
            typeof(AppVersionInfo).Assembly.GetCustomAttribute<T>().ThrowIfArgumentNull();
    }
}
