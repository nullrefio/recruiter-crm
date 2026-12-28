using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.RateLimiting;
using Nullref.Common.ModelBases.Models;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Nullref.RecruiterCrm.WebsiteApi.Controllers;
using Swashbuckle.AspNetCore.Annotations;
using static Nullref.RecruiterCrm.WebsiteApi.ValidatorTests.Assemblies;

namespace Nullref.RecruiterCrm.WebsiteApi.ValidatorTests;

/// <summary>standards.md §15–§16, enforced.</summary>
public class ControllerConventionTests
{
    [Fact]
    public void EveryAction_HasASwaggerSummary()
        => AssertNone(Actions.Where(m => m.GetCustomAttribute<SwaggerOperationAttribute>()?.Summary is not { Length: > 0 }).Select(Name),
            "Actions without [SwaggerOperation(Summary = ...)]");

    /// <summary>
    /// Every action states who may call it: <c>[HasPermission(...)]</c>, or <c>[HasPermissionSkipValidate]</c> for the deliberate
    /// exceptions below (standards.md sections 15 and 21).
    /// </summary>
    [Fact]
    public void EveryAction_HasAPermissionAttribute()
        => AssertNone(Actions.Where(m =>
                !m.GetCustomAttributes<HasPermissionAttribute>().Any()
                && m.GetCustomAttribute<HasPermissionSkipValidateAttribute>() is null
                && m.DeclaringType!.GetCustomAttribute<HasPermissionSkipValidateAttribute>() is null)
            .Select(Name), "Actions with neither [HasPermission] nor [HasPermissionSkipValidate]");

    /// <summary>
    /// The deliberate exceptions to "every action is permission-gated", by name. A new entry here is a decision that a route needs no
    /// permission, so it is made in code review and not by forgetting the attribute: it must also be written into the route table in
    /// WebsiteApi/AGENTS.md. The named filter is the standard's way of recording an exception (section 25).
    /// </summary>
    private static readonly string[] PermissionSkippingActions =
    [
        "AuthController.ExecuteLogin",
        "AuthController.GetMe",
        "AuthController.UpdateNoReturnPassword",
        "MessagingStatusController.Get",
        "WebhookController.ExecuteTwilioReply",
        "WebhookController.ExecuteTwilioStatus",
        "WebhookController.ExecuteSes",
        "UnsubscribeController.GetUnsubscribe",
        "UnsubscribeController.ExecuteUnsubscribe",
    ];

    /// <summary>Only the actions named above may skip the permission check, and they may not also carry a permission attribute.</summary>
    [Fact]
    public void OnlyTheNamedActions_SkipThePermissionCheck()
        => AssertNone(Actions.Where(m => m.GetCustomAttribute<HasPermissionSkipValidateAttribute>() is not null)
                .Where(m => !PermissionSkippingActions.Contains(Name(m)) || m.GetCustomAttributes<HasPermissionAttribute>().Any())
                .Select(Name),
            "Actions that skip the permission check without being on the named list (or that carry both attributes)");

    [Fact]
    public void EveryNamedException_StillExists()
        => AssertNone(PermissionSkippingActions.Except(Actions.Select(Name)),
            "Named permission-skipping actions that no longer exist (remove them from the list)");

    /// <summary>
    /// The only anonymous actions: sign-in, the three provider webhooks and the unsubscribe page. Marked on the action, never the class
    /// (ASP0026), and every one is rate-limited (standards section 15).
    /// </summary>
    private static readonly string[] AnonymousActions =
    [
        "AuthController.ExecuteLogin",
        "WebhookController.ExecuteTwilioReply",
        "WebhookController.ExecuteTwilioStatus",
        "WebhookController.ExecuteSes",
        "UnsubscribeController.GetUnsubscribe",
        "UnsubscribeController.ExecuteUnsubscribe",
    ];

    [Fact]
    public void OnlyTheNamedActions_AreAnonymous()
        => AssertNone(Actions.Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
                .Select(Name).Except(AnonymousActions)
                .Concat(AnonymousActions.Where(n => Actions.Where(m => Name(m) == n).All(m => m.GetCustomAttribute<AllowAnonymousAttribute>() is null))
                    .Select(n => n + " (should be anonymous)")),
            "Anonymous actions that are not on the named list, or listed ones that are not anonymous");

    [Fact]
    public void EveryAnonymousAction_IsRateLimited()
        => AssertNone(Actions.Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() is not null
                    && m.GetCustomAttribute<EnableRateLimitingAttribute>() is null)
                .Select(Name),
            "Anonymous actions without [EnableRateLimiting]");

    /// <summary>The provider endpoints answer a bare status, take no parameters (the signature covers the raw request) and stay out of Swagger.</summary>
    [Fact]
    public void TheProviderEndpoints_AreBareHiddenAndParameterless()
        => AssertNone(Actions.Where(m => m.DeclaringType == typeof(WebhookController))
                .Where(m => m.GetCustomAttribute<NoErrorBodyAttribute>() is null || m.GetParameters().Length > 0
                    || m.DeclaringType!.GetCustomAttribute<ApiExplorerSettingsAttribute>()?.IgnoreApi != true)
                .Select(Name),
            "Webhook actions that are missing [NoErrorBody], take parameters, or are visible in Swagger");

    [Fact]
    public void TheUnsubscribeController_IsHiddenFromSwagger()
        => Assert.True(typeof(UnsubscribeController).GetCustomAttribute<ApiExplorerSettingsAttribute>()?.IgnoreApi == true);

    [Fact]
    public void EveryController_HasASwaggerTag_AndARoute()
        => AssertNone(ControllerTypes.Where(t => t.GetCustomAttribute<SwaggerTagAttribute>() is null || t.GetCustomAttribute<RouteAttribute>() is null).Select(t => t.Name),
            "Controllers without [SwaggerTag] or [Route]");

    [Fact]
    public void EveryController_HasAMainPathConstant()
        => AssertNone(ControllerTypes.Where(t => t.GetField("ControllerMainPath", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.IsLiteral != true).Select(t => t.Name),
            "Controllers without an internal const ControllerMainPath (tests build their URLs from these)");

    [Fact]
    public void EveryController_IsInTheControllersNamespace_AndDerivesFromTheBase()
        => AssertNone(Api.GetTypes().Where(t => t.IsClass && !t.IsAbstract && t.Name.EndsWith("Controller", StringComparison.Ordinal))
                .Where(t => !typeof(AppControllerBase).IsAssignableFrom(t) || t.Namespace?.StartsWith("Nullref.RecruiterCrm.WebsiteApi.Controllers", StringComparison.Ordinal) != true)
                .Select(t => t.FullName!),
            "Controller classes outside Controllers/ or not deriving from AppControllerBase");

    [Fact]
    public void ActionsReturn_AnActionResult()
        => AssertNone(Actions.Where(m => m.ReturnType != typeof(Task<ActionResult>)
                    && !(m.ReturnType.IsGenericType && m.ReturnType.GetGenericTypeDefinition() == typeof(Task<>)
                         && m.ReturnType.GetGenericArguments()[0].IsGenericType
                         && m.ReturnType.GetGenericArguments()[0].GetGenericTypeDefinition() == typeof(ActionResult<>)))
                .Select(Name),
            "Actions not returning Task<ActionResult> or Task<ActionResult<T>>");

    [Fact]
    public void NoActionExposesADatabaseEntity()
        => AssertNone(Actions.SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType)
                    .SelectMany(Flatten).Where(x => x.Namespace == EntityNamespace)
                    .Select(x => $"{Name(m)} uses {x.Name}")),
            "Actions taking or returning a database entity (standards section 15)");

    private static IEnumerable<Type> Flatten(Type type)
    {
        yield return type;
        if (type.IsGenericType)
            foreach (var argument in type.GetGenericArguments().SelectMany(Flatten))
                yield return argument;
    }

    [Fact]
    public void NoController_MixesClassLevelAllowAnonymousWithAuthorizeActions()
        => AssertNone(ControllerTypes.Where(t => t.GetCustomAttribute<AllowAnonymousAttribute>() is not null
                && t.GetMethods().Any(m => m.GetCustomAttributes<AuthorizeAttribute>().Any()))
            .Select(t => t.Name), "Controllers with class-level [AllowAnonymous] and [Authorize] actions (ASP0026)");

    /// <summary>
    /// Every parameter is <c>[Required]</c> and has a binding source (standards.md section 15). Unlike the reference codebase this one
    /// has no exceptions: there is no optional query value with a default and no file upload.
    /// </summary>
    [Fact]
    public void EveryParameter_IsRequired_AndHasABindingSource()
        => AssertNone(Actions.SelectMany(m => m.GetParameters()
                .Where(p => p.GetCustomAttribute<RequiredAttribute>() is null
                    || p.GetCustomAttributes().OfType<IBindingSourceMetadata>().FirstOrDefault() is null)
                .Select(p => $"{Name(m)}({p.Name})")),
            "Action parameters missing [Required] or a [From*] attribute");

    [Fact]
    public void ReferenceTypeParameters_AreModels()
        => AssertNone(Actions.SelectMany(m => m.GetParameters()
                .Where(p => !p.ParameterType.IsValueType && p.ParameterType != typeof(string) && p.ParameterType != typeof(IFormFile)
                    && !typeof(IModel).IsAssignableFrom(p.ParameterType) && !typeof(ISearchCriteria).IsAssignableFrom(p.ParameterType))
                .Select(p => $"{Name(m)}({p.Name}: {p.ParameterType.Name})")),
            "Reference-type parameters that are not IModel/ISearchCriteria");

    [Fact]
    public void SearchCriteria_AreBoundFromQuery()
        => AssertNone(Actions.SelectMany(m => m.GetParameters()
                .Where(p => typeof(ISearchCriteria).IsAssignableFrom(p.ParameterType) && p.GetCustomAttribute<FromQueryAttribute>() is null)
                .Select(p => $"{Name(m)}({p.Name})")),
            "ISearchCriteria parameters not bound [FromQuery]");

    [Fact]
    public void FromBody_IsNeverOnAGet_AndOnlyOnReferenceTypes()
        => AssertNone(Actions.SelectMany(m => m.GetParameters()
                .Where(p => p.GetCustomAttribute<FromBodyAttribute>() is not null
                    && (m.GetCustomAttribute<HttpGetAttribute>() is not null || p.ParameterType.IsValueType))
                .Select(p => $"{Name(m)}({p.Name})")),
            "[FromBody] on a GET or on a value type");

    [Fact]
    public void ActionNames_MatchTheirVerb()
    {
        static string[] Allowed(MethodInfo m) => m.GetCustomAttribute<HttpMethodAttribute>()!.HttpMethods.First() switch
        {
            "GET" => ["Get"],
            "POST" => ["Create", "Queue", "Execute", "Upload"],
            "PUT" => ["Update", "Execute"],
            "PATCH" => ["Update", "Execute"],
            "DELETE" => ["Delete"],
            _ => [],
        };
        AssertNone(Actions.Where(m => !Allowed(m).Any(p => m.Name.StartsWith(p, StringComparison.Ordinal))).Select(m => $"{Name(m)} [{m.GetCustomAttribute<HttpMethodAttribute>()!.HttpMethods.First()}]"),
            "Action names whose prefix does not match the HTTP verb");
    }

    [Fact]
    public void DefaultApiResponses_CoverEveryAction()
        => DefaultApiResponses.CheckControllerActions(Api);

    [Fact]
    public void NoReturnActions_ReturnAPlainActionResult()
        => AssertNone(Actions.Where(m => m.Name.EndsWith("NoReturn") && m.ReturnType != typeof(Task<ActionResult>)).Select(Name),
            "*NoReturn actions not returning Task<ActionResult>");

    [Fact]
    public void RoutePathConstants_AreLowercase()
        => AssertNone(ControllerTypes.SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string) && f.Name.EndsWith("Path"))
                .Select(f => (Field: $"{t.Name}.{f.Name}", Value: (string)f.GetRawConstantValue()!))
                // route-parameter names inside {...} keep their C# casing; only the literal segments are checked
                .Where(x => System.Text.RegularExpressions.Regex.Replace(x.Value, @"\{[^}]*\}", "") is var lit && lit != lit.ToLowerInvariant())
                .Select(x => $"{x.Field} = \"{x.Value}\"")),
            "Route path constants with upper-case segments");

    [Fact]
    public void Controllers_OnlyTakeTheLoggerAndTheMediator()
        => AssertNone(ControllerTypes.SelectMany(t => t.GetConstructors().SelectMany(c => c.GetParameters())
                .Where(p => p.ParameterType != typeof(Microsoft.Extensions.Logging.ILoggerFactory) && p.ParameterType != typeof(MediatR.IMediator))
                .Select(p => $"{t.Name}({p.ParameterType.Name} {p.Name})")),
            "Controllers injecting something other than ILoggerFactory/IMediator (standards.md §14: controllers never call services directly)");
}
