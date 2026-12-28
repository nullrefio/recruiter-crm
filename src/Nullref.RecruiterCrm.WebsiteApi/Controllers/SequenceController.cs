using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>
/// Outreach sequences and their numbered steps. A sequence that has been used (an enrolment is running, or a message was ever sent
/// from it) is frozen: its steps cannot change. Enrolling prospects is <c>SequenceEnrollmentController</c>.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Sequences")]
public class SequenceController : AppControllerBase
{
    internal const string ControllerMainPath = "sequence";
    internal const string SequenceIdPath = "{sequenceId:guid}";
    internal const string StepPath = SequenceIdPath + "/step";

    public SequenceController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewSequences)]
    [SwaggerOperation(Summary = "Lists sequences, paged, with their step and enrolment counts")]
    public async Task<ActionResult<PaginatedResponseModel<SequenceListModel>>> Get([FromQuery, Required] SequenceListQueryModel query)
        => Ok(await _mediator.Send(new GetSequenceQuery(query)));

    [HttpGet(SequenceIdPath)]
    [HasPermission(PermissionConstants.ViewSequences)]
    [SwaggerOperation(Summary = "Gets a sequence with its steps and whether the steps can still be edited")]
    public async Task<ActionResult<SequenceModel>> GetSequence([FromRoute, Required] Guid sequenceId)
        => Ok(await _mediator.Send(new FindSequenceQuery(sequenceId)));

    [HttpPost]
    [HasPermission(PermissionConstants.ManageSequences)]
    [SwaggerOperation(Summary = "Creates a sequence owned by the caller, with its steps (at most 10; every template must exist, be active and match the step's channel)")]
    public async Task<ActionResult<SequenceModel>> Create([FromBody, Required] CreateSequenceModel model)
        => CreatedBody(await _mediator.Send(new CreateSequenceCommand(model)));

    [HttpPut(SequenceIdPath)]
    [HasPermission(PermissionConstants.ManageSequences)]
    [SwaggerOperation(Summary = "Renames a sequence or switches it on or off; off pauses dispatch and keeps every enrolment's place (owner or admin)")]
    public async Task<ActionResult<SequenceModel>> Update([FromRoute, Required] Guid sequenceId, [FromBody, Required] UpdateSequenceModel model)
        => Ok(await _mediator.Send(new UpdateSequenceCommand(sequenceId, model)));

    [HttpPut(StepPath)]
    [HasPermission(PermissionConstants.ManageSequences)]
    [SwaggerOperation(Summary = "Replaces a sequence's steps as a whole list, numbered by position (owner or admin; 409 once the sequence has been used)")]
    public async Task<ActionResult<SequenceModel>> UpdateSteps([FromRoute, Required] Guid sequenceId, [FromBody, Required] ReplaceSequenceStepsModel model)
        => Ok(await _mediator.Send(new ReplaceStepsSequenceCommand(sequenceId, model)));
}
