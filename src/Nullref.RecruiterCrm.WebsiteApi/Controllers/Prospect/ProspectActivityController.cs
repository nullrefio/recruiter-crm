using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers.Prospect;

/// <summary>
/// A prospect's contact log. People log calls, notes and meetings here; emails and texts appear on the timeline only because the
/// messaging pipeline writes them.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Prospect activity")]
public class ProspectActivityController : AppControllerBase
{
    internal const string ControllerMainPath = ProspectController.ControllerMainPath + "/{prospectId:guid}/activity";
    internal const string NotePath = "{activityId:guid}/note";

    public ProspectActivityController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Gets a prospect's timeline, newest first, paged")]
    public async Task<ActionResult<PaginatedResponseModel<ActivityModel>>> Get(
        [FromRoute, Required] Guid prospectId,
        [FromQuery, Required] ActivityListQueryModel query)
        => Ok(await _mediator.Send(new GetActivityQuery(prospectId, query)));

    [HttpPost]
    [HasPermission(PermissionConstants.LogActivity)]
    [SwaggerOperation(Summary = "Logs a call, note or meeting against a prospect (422 for an email or text type, which only the pipeline writes)")]
    public async Task<ActionResult<ActivityModel>> Create([FromRoute, Required] Guid prospectId, [FromBody, Required] LogActivityModel model)
        => CreatedBody(await _mediator.Send(new LogActivityCommand(prospectId, model)));

    [HttpPut(NotePath)]
    [HasPermission(PermissionConstants.LogActivity)]
    [SwaggerOperation(Summary = "Corrects the text of a note someone logged; the only edit the log allows")]
    public async Task<ActionResult<ActivityModel>> UpdateNote(
        [FromRoute, Required] Guid prospectId,
        [FromRoute, Required] Guid activityId,
        [FromBody, Required] CorrectNoteModel model)
        => Ok(await _mediator.Send(new CorrectNoteActivityCommand(prospectId, activityId, model)));
}
