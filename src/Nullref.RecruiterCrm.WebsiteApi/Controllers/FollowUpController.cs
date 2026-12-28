using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>
/// Follow-up tasks (the "today" screen). "Today" is the caller's own day, in the caller's time zone. Creating a task is
/// <c>ProspectFollowUpController</c>, because it belongs to a prospect.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Follow-ups")]
public class FollowUpController : AppControllerBase
{
    internal const string ControllerMainPath = "follow-up";
    internal const string FollowUpIdPath = "{followUpTaskId:guid}";
    internal const string SummaryPath = "summary";
    internal const string CompletePath = FollowUpIdPath + "/complete";
    internal const string ReopenPath = FollowUpIdPath + "/reopen";

    public FollowUpController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Lists follow-up tasks by view (open, due today, overdue, done); with no filter, the caller's own assignments")]
    public async Task<ActionResult<PaginatedResponseModel<FollowUpTaskModel>>> Get([FromQuery, Required] FollowUpTaskListQueryModel query)
        => Ok(await _mediator.Send(new GetFollowUpTaskQuery(query)));

    [HttpGet(SummaryPath)]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Gets the counts the today screen shows: open, due today, overdue")]
    public async Task<ActionResult<FollowUpSummaryModel>> GetSummary()
        => Ok(await _mediator.Send(new GetSummaryFollowUpTaskQuery()));

    [HttpGet(FollowUpIdPath)]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Gets one follow-up task (404 when its prospect is not one the caller may see)")]
    public async Task<ActionResult<FollowUpTaskModel>> GetFollowUp([FromRoute, Required] Guid followUpTaskId)
        => Ok(await _mediator.Send(new FindFollowUpTaskQuery(followUpTaskId)));

    [HttpPut(FollowUpIdPath)]
    [HasPermission(PermissionConstants.ManageFollowUps)]
    [SwaggerOperation(Summary = "Changes a follow-up task (422 once it is done; reopen it first)")]
    public async Task<ActionResult<FollowUpTaskModel>> Update([FromRoute, Required] Guid followUpTaskId, [FromBody, Required] UpdateFollowUpTaskModel model)
        => Ok(await _mediator.Send(new UpdateFollowUpTaskCommand(followUpTaskId, model)));

    [HttpPost(CompletePath)]
    [HasPermission(PermissionConstants.ManageFollowUps)]
    [SwaggerOperation(Summary = "Marks a follow-up task done; repeating it changes nothing")]
    public async Task<ActionResult<FollowUpTaskModel>> ExecuteComplete([FromRoute, Required] Guid followUpTaskId)
        => Ok(await _mediator.Send(new CompleteFollowUpTaskCommand(followUpTaskId)));

    [HttpPost(ReopenPath)]
    [HasPermission(PermissionConstants.ManageFollowUps)]
    [SwaggerOperation(Summary = "Reopens a done follow-up task; repeating it changes nothing")]
    public async Task<ActionResult<FollowUpTaskModel>> ExecuteReopen([FromRoute, Required] Guid followUpTaskId)
        => Ok(await _mediator.Send(new ReopenFollowUpTaskCommand(followUpTaskId)));
}
