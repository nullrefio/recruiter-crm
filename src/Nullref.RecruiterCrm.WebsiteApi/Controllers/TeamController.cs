using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Team.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Team.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>Teams, read-only. No management endpoints.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Teams")]
public class TeamController : AppControllerBase
{
    internal const string ControllerMainPath = "team";

    public TeamController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Lists teams by name: an admin sees every team, anyone else sees only their own (none when they have no team)")]
    public async Task<ActionResult<ListItemsModel<TeamModel>>> Get()
        => Ok(await _mediator.Send(new GetTeamQuery()));
}
