using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>
/// The API-wide response conventions, matched to action names by prefix — a method called
/// <c>GetSomething</c> automatically documents 200/401/403/404/422/429 without repeating six
/// attributes on every action. <see cref="CheckControllerActions"/> is the enforcement: it fails
/// the build's smoke test if an action is named something the conventions do not cover, so a
/// mis-named action is caught rather than silently documented as returning nothing.
/// </summary>
[ExcludeFromCodeCoverage]
public static class DefaultApiResponses
{
    public static void CheckControllerActions(Assembly asm)
    {
        var allActions = asm.GetTypes()
            .Where(type => typeof(AppControllerBase).IsAssignableFrom(type))
            .SelectMany(type =>
                type.GetMethods(BindingFlags.Instance | BindingFlags.DeclaredOnly | BindingFlags.Public))
            .Select(x => new
            {
                ControllerName = x.DeclaringType?.Name,
                ActionName = x.Name
            })
            .ToList();

        var withInvalidAccepted = allActions
            .Where(x => HasActionName(x.ActionName) && HasAcceptedName(x.ActionName))
            .Select(x => $"{x.ControllerName}.{x.ActionName}");
        var error = string.Join(Environment.NewLine, withInvalidAccepted);
        if (!string.IsNullOrEmpty(error))
        {
            throw new InvalidOperationException("Accepted response cannot implement action name." + Environment.NewLine + error);
        }

        var actionsWithInvalidName = allActions
            .Where(x => !HasActionName(x.ActionName) && !HasAcceptedName(x.ActionName))
            .Select(x => $"{x.ControllerName}.{x.ActionName}");
        error = string.Join(Environment.NewLine, actionsWithInvalidName);
        if (!string.IsNullOrEmpty(error))
        {
            throw new InvalidOperationException("Action has invalid name." + Environment.NewLine + error);
        }
    }

    // Declaration order matters: ASP.NET Core applies the FIRST convention method whose name is a
    // prefix of the action, so every "...NoReturn" variant is declared before its shorter prefix.
    private static bool HasActionName(string actionName)
    {
        return actionName.StartsWith(nameof(Get)) ||
               actionName.StartsWith(nameof(Create)) ||
               actionName.StartsWith(nameof(CreateNoReturn)) ||
               actionName.StartsWith(nameof(Update)) ||
               actionName.StartsWith(nameof(UpdateNoReturn)) ||
               actionName.StartsWith(nameof(Delete)) ||
               actionName.StartsWith(nameof(Upload)) ||
               actionName.StartsWith(nameof(Execute)) ||
               actionName.StartsWith(nameof(Queue));
    }

    private static bool HasAcceptedName(string actionName)
    {
        return actionName.EndsWith(nameof(Accepted));
    }

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void GetNoReturn(
        [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
        params int[] list)
    {
    }

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Get(
        [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
        params int[] list)
    {
    }

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void CreateNoReturn(
        [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
        params int[] list)
    {
    }

    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Create(
        [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
        params int[] list)
    {
    }

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void UpdateNoReturn(
        [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
        params int[] list)
    {
    }

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Update(
        [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
        params int[] list)
    {
    }

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Execute(
        [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
        params int[] list)
    {
    }

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Delete(
        [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
        params int[] list)
    {
    }

    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Suffix)]
    public static void Accepted(
        [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Suffix)]
        params int[] list)
    {
    }

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Upload(
        [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
        params int[] list)
    {
    }

    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
    public static void Queue(
        [ApiConventionNameMatch(ApiConventionNameMatchBehavior.Prefix)]
        params int[] list)
    {
    }
}
