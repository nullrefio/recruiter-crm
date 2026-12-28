using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;

namespace Nullref.RecruiterCrm.WebsiteApi.Attributes;

/// <summary>
/// Gates a controller action behind one or more <see cref="PermissionConstants"/> (standards.md section 21). The caller
/// needs <b>any</b> of the listed permissions. Permissions are read from the caller's database row on every request
/// (<see cref="IAccessService.GetPermissions"/>), never from the token.
/// </summary>
/// <remarks>
/// This is only the first gate. The row-level rule (a recruiter sees only own prospects, a team lead the team's) is
/// applied again inside the service, because hiding an endpoint says nothing about which rows it may return.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public class HasPermissionAttribute : TypeFilterAttribute
{
    public HasPermissionAttribute(PermissionConstants permission) : base(typeof(CheckPermissionFilter))
    {
        Arguments = [new[] { permission }];
    }

    public HasPermissionAttribute(params PermissionConstants[] permissions) : base(typeof(CheckPermissionFilter))
    {
        Arguments = [permissions];
    }
}

/// <summary>
/// Opts an action out of the "every action needs <c>[HasPermission]</c>" convention, for the few that run before a
/// caller has permissions to check (login) or need only a signed-in user.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class HasPermissionSkipValidateAttribute : Attribute
{
}

public class CheckPermissionFilter : IAsyncActionFilter
{
    private readonly PermissionConstants[] _permissions;
    private readonly IUserContextService _userContextService;
    private readonly IAccessService _accessService;

    public CheckPermissionFilter(PermissionConstants[] permissions, IUserContextService userContextService, IAccessService accessService)
    {
        _permissions = permissions.ThrowIfArgumentNull();
        _userContextService = userContextService.ThrowIfArgumentNull();
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!_userContextService.HasUserValue)
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        IReadOnlyCollection<PermissionConstants> effective;
        try
        {
            effective = await _accessService.GetPermissions();
        }
        catch (Nullref.Common.ModelBases.Exceptions.ForbiddenException)
        {
            // A missing or deactivated seat holds nothing.
            context.Result = new ForbidResult();
            return;
        }

        if (_permissions.Any(effective.Contains))
        {
            await next();
            return;
        }

        context.Result = new ForbidResult();
    }
}
