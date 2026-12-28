using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>The global do-not-contact list, keyed by address or number. Admin only.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Suppression list")]
public class SuppressionController : AppControllerBase
{
    internal const string ControllerMainPath = "suppression";
    internal const string SuppressionIdPath = "{suppressionId:guid}";

    public SuppressionController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ManageSuppression)]
    [SwaggerOperation(Summary = "Lists the suppression entries, paged and filterable (admins only)")]
    public async Task<ActionResult<PaginatedResponseModel<SuppressionModel>>> Get([FromQuery, Required] SuppressionListQueryModel query)
        => Ok(await _mediator.Send(new GetSuppressionQuery(query)));

    [HttpPost]
    [HasPermission(PermissionConstants.ManageSuppression)]
    [SwaggerOperation(Summary = "Adds a phone number or email address to the suppression list, whatever its consent (admins only; 409 when it is already there)")]
    public async Task<ActionResult<SuppressionModel>> Create([FromBody, Required] CreateSuppressionModel model)
        => CreatedBody(await _mediator.Send(new CreateSuppressionCommand(model)));

    [HttpDelete(SuppressionIdPath)]
    [HasPermission(PermissionConstants.ManageSuppression)]
    [SwaggerOperation(Summary = "Removes a suppression entry (needs the manage-suppression and manage-settings permissions, which today only an admin holds)")]
    public async Task<ActionResult> Delete([FromRoute, Required] Guid suppressionId)
    {
        await _mediator.Send(new DeleteSuppressionCommand(suppressionId));
        return NoContent();
    }
}
