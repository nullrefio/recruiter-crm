using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers.Prospect;

/// <summary>Consent per contact point and channel. A grant and its withdrawal are one row; nothing is deleted.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Prospect consent")]
public class ProspectConsentController : AppControllerBase
{
    internal const string ControllerMainPath = ProspectController.ControllerMainPath + "/{prospectId:guid}/consent";
    internal const string WithdrawPath = "{consentId:guid}/withdraw";

    public ProspectConsentController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Lists a prospect's consent records, grants and withdrawals, newest first")]
    public async Task<ActionResult<ListItemsModel<ConsentModel>>> Get([FromRoute, Required] Guid prospectId)
        => Ok(await _mediator.Send(new GetConsentQuery(prospectId)));

    [HttpPost]
    [HasPermission(PermissionConstants.ManageConsent)]
    [SwaggerOperation(Summary = "Records that the prospect agreed to be contacted on a channel at a contact point, with the wording they were shown (422 when the stage, channel, point or suppression forbid it, 409 when an active grant exists)")]
    public async Task<ActionResult<ConsentModel>> Create([FromRoute, Required] Guid prospectId, [FromBody, Required] RecordConsentModel model)
        => CreatedBody(await _mediator.Send(new RecordConsentCommand(prospectId, model)));

    [HttpPost(WithdrawPath)]
    [HasPermission(PermissionConstants.ManageConsent)]
    [SwaggerOperation(Summary = "Records that the prospect withdrew consent; always allowed, also for a do-not-contact prospect (409 when already withdrawn)")]
    public async Task<ActionResult<ConsentModel>> ExecuteWithdraw(
        [FromRoute, Required] Guid prospectId,
        [FromRoute, Required] Guid consentId,
        [FromBody, Required] WithdrawConsentModel model)
        => Ok(await _mediator.Send(new WithdrawConsentCommand(prospectId, consentId, model)));
}
