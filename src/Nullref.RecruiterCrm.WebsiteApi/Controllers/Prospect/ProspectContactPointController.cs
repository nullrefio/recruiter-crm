using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers.Prospect;

/// <summary>A prospect's phone numbers and email addresses. There is no delete: a bad one is marked inactive.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Prospect contact points")]
public class ProspectContactPointController : AppControllerBase
{
    internal const string ControllerMainPath = ProspectController.ControllerMainPath + "/{prospectId:guid}/contact-point";
    internal const string ContactPointIdPath = "{contactPointId:guid}";

    public ProspectContactPointController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewOwnProspects, PermissionConstants.ViewTeamProspects, PermissionConstants.ViewAllProspects)]
    [SwaggerOperation(Summary = "Lists a prospect's contact points, each flagged when its value is on the suppression list")]
    public async Task<ActionResult<ListItemsModel<ContactPointModel>>> Get([FromRoute, Required] Guid prospectId)
        => Ok(await _mediator.Send(new GetContactPointQuery(prospectId)));

    [HttpPost]
    [HasPermission(PermissionConstants.EditProspects)]
    [SwaggerOperation(Summary = "Adds a phone number or email address to a prospect (normalised; 409 when the prospect already has it)")]
    public async Task<ActionResult<ContactPointModel>> Create([FromRoute, Required] Guid prospectId, [FromBody, Required] CreateContactPointModel model)
        => CreatedBody(await _mediator.Send(new CreateContactPointCommand(prospectId, model)));

    [HttpPut(ContactPointIdPath)]
    [HasPermission(PermissionConstants.EditProspects)]
    [SwaggerOperation(Summary = "Changes a contact point's kind, primary flag or active flag; its value cannot be edited")]
    public async Task<ActionResult<ContactPointModel>> Update(
        [FromRoute, Required] Guid prospectId,
        [FromRoute, Required] Guid contactPointId,
        [FromBody, Required] UpdateContactPointModel model)
        => Ok(await _mediator.Send(new UpdateContactPointCommand(prospectId, contactPointId, model)));
}
