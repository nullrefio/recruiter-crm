using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.User.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.User.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>Users, read-only: for the owner picker, the follow-up assignee list and showing who is who. No management endpoints.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Users")]
public class UserController : AppControllerBase
{
    internal const string ControllerMainPath = "user";

    public UserController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Lists users, paged and filterable by role, team and active flag: an admin sees everyone, anyone else sees themselves and their own team. No password hash is ever returned")]
    public async Task<ActionResult<PaginatedResponseModel<UserModel>>> Get([FromQuery, Required] UserListQueryModel query)
        => Ok(await _mediator.Send(new GetUserQuery(query)));
}
