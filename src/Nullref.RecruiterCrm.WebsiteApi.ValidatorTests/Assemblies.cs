using Nullref.Common.ModelBases.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core;
using Nullref.RecruiterCrm.WebsiteApi.Controllers;

namespace Nullref.RecruiterCrm.WebsiteApi.ValidatorTests;

/// <summary>The assemblies and type sets every convention test walks.</summary>
internal static class Assemblies
{
    public static readonly Assembly Api = typeof(AppControllerBase).Assembly;
    public static readonly Assembly Services = typeof(ServiceBase).Assembly;
    public static readonly Assembly Data = typeof(DataContext).Assembly;

    public const string EntityNamespace = "Nullref.RecruiterCrm.DataStorage.Entity";

    public static IEnumerable<Type> ControllerTypes => Api.GetTypes()
        .Where(t => !t.IsAbstract && typeof(AppControllerBase).IsAssignableFrom(t));

    public static IEnumerable<MethodInfo> Actions => ControllerTypes
        .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
        .Where(m => m.GetCustomAttributes().Any(a => a is Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute));

    /// <summary>Every <c>IModel</c> in the service layer and the API.</summary>
    public static IEnumerable<Type> Models => Services.GetTypes().Concat(Api.GetTypes())
        .Where(t => t.IsClass && !t.IsAbstract && typeof(IModel).IsAssignableFrom(t));

    public static IEnumerable<Type> ServiceTypes => Services.GetTypes()
        .Where(t => t.IsClass && !t.IsAbstract && typeof(ServiceBase).IsAssignableFrom(t));

    public static string Name(MethodInfo m) => $"{m.DeclaringType!.Name}.{m.Name}";
    public static string Name(PropertyInfo p) => $"{p.DeclaringType!.Name}.{p.Name}";

    public static void AssertNone(IEnumerable<string> failures, string rule)
    {
        var list = failures.Distinct().OrderBy(x => x).ToList();
        Assert.True(list.Count == 0, $"{rule} ({list.Count}):{Environment.NewLine}  " + string.Join(Environment.NewLine + "  ", list));
    }
}
