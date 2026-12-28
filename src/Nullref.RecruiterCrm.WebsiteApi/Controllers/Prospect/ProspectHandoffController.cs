using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers.Prospect;

/// <summary>
/// Hand-off of a prospect to HireHub as a candidate. This only queues the push (a background job sends it when
/// <c>Hirehub:Enabled</c> is on) and sends no message to the prospect.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Prospect hand-off")]
public class ProspectHandoffController : AppControllerBase
{
    internal const string ControllerMainPath = ProspectController.ControllerMainPath + "/{prospectId:guid}/handoff";
    internal const string RetryPath = "retry";

    public ProspectHandoffController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Gets the hand-off of a prospect and its sync status (404 when it has none)")]
    public async Task<ActionResult<HandoffModel>> Get([FromRoute, Required] Guid prospectId)
        => Ok(await _mediator.Send(new GetHandoffQuery(prospectId)));

    [HttpPost]
    [HasPermission(PermissionConstants.HandOffProspects)]
    [SwaggerOperation(Summary = "Hands the prospect to HireHub: sets the stage to Handed off, ends their sequences and queues the push; repeating it returns the same hand-off (422 without a personal email or for a do-not-contact prospect)")]
    public async Task<ActionResult<HandoffModel>> ExecuteHandOff([FromRoute, Required] Guid prospectId)
        => Ok(await _mediator.Send(new HandOffHandoffCommand(prospectId)));

    [HttpPost(RetryPath)]
    [HasPermission(PermissionConstants.HandOffProspects)]
    [SwaggerOperation(Summary = "Queues a failed hand-off to be pushed again; any other status is returned unchanged")]
    public async Task<ActionResult<HandoffModel>> ExecuteRetry([FromRoute, Required] Guid prospectId)
        => Ok(await _mediator.Send(new RetryHandoffCommand(prospectId)));
}
