using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>
/// Prospects. Every read and write is scoped in the service to the rows the caller may see (own, the team's, or all): a prospect
/// outside the scope is a 404, the same as one that does not exist.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Prospects")]
public class ProspectController : AppControllerBase
{
    internal const string ControllerMainPath = "prospect";
    internal const string ProspectIdPath = "{prospectId:guid}";
    internal const string StagePath = ProspectIdPath + "/stage";
    internal const string OwnerPath = ProspectIdPath + "/owner";
    internal const string ContactabilityPath = ProspectIdPath + "/contactability";

    public ProspectController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Lists the prospects the caller may see, paged; filters (stage, owner, state) and the name search only narrow that scope")]
    public async Task<ActionResult<PaginatedResponseModel<ProspectListModel>>> Get([FromQuery, Required] ProspectListQueryModel query)
        => Ok(await _mediator.Send(new GetProspectQuery(query)));

    [HttpGet(ProspectIdPath)]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Gets one prospect with its contact points (404 when it is not one the caller may see)")]
    public async Task<ActionResult<ProspectModel>> GetProspect([FromRoute, Required] Guid prospectId)
        => Ok(await _mediator.Send(new FindProspectQuery(prospectId)));

    [HttpPost]
    [HasPermission(PermissionConstants.EditProspects)]
    [SwaggerOperation(Summary = "Creates a prospect owned by the caller, or by the person named when the caller is a team lead or admin (409 for an NPI that already exists)")]
    public async Task<ActionResult<ProspectModel>> Create([FromBody, Required] CreateProspectModel model)
        => CreatedBody(await _mediator.Send(new CreateProspectCommand(model)));

    [HttpPut(ProspectIdPath)]
    [HasPermission(PermissionConstants.EditProspects)]
    [SwaggerOperation(Summary = "Updates a prospect's details; the NPI, owner and stage are not changed here")]
    public async Task<ActionResult<ProspectModel>> Update([FromRoute, Required] Guid prospectId, [FromBody, Required] UpdateProspectModel model)
        => Ok(await _mediator.Send(new UpdateProspectCommand(prospectId, model)));

    [HttpPut(StagePath)]
    [HasPermission(PermissionConstants.EditProspects)]
    [SwaggerOperation(Summary = "Moves a prospect to another stage; Do not contact also suppresses every contact point, leaving it needs an admin, and Handed off is set only by the hand-off")]
    public async Task<ActionResult<ProspectModel>> UpdateStage([FromRoute, Required] Guid prospectId, [FromBody, Required] ChangeProspectStageModel model)
        => Ok(await _mediator.Send(new ChangeStageProspectCommand(prospectId, model)));

    [HttpPut(OwnerPath)]
    [HasPermission(PermissionConstants.EditProspects)]
    [SwaggerOperation(Summary = "Gives a prospect to another recruiter (team leads within their team, admins anywhere)")]
    public async Task<ActionResult<ProspectModel>> UpdateOwner([FromRoute, Required] Guid prospectId, [FromBody, Required] ReassignProspectModel model)
        => Ok(await _mediator.Send(new ReassignProspectCommand(prospectId, model)));

    [HttpGet(ContactabilityPath)]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Says, for text and for email, whether the prospect could be contacted now and if not why (the answer of the send gate)")]
    public async Task<ActionResult<ProspectContactabilityModel>> GetContactability([FromRoute, Required] Guid prospectId)
        => Ok(await _mediator.Send(new GetContactabilityProspectQuery(prospectId)));
}
