using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>The roles and the permissions each holds (the admin screen).</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Roles")]
public class RoleController : AppControllerBase
{
    internal const string ControllerMainPath = "role";

    public RoleController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ManageUsers)]
    [SwaggerOperation(Summary = "Lists every role with the permissions it holds (admins only)")]
    public async Task<ActionResult<ListItemsModel<RolePermissionsModel>>> Get()
        => Ok(await _mediator.Send(new GetRolesAccessQuery()));
}
