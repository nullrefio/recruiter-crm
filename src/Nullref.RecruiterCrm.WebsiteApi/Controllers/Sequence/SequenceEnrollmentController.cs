using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Models;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers.Sequence;

/// <summary>Enrolling prospects in a sequence. Listing, pausing and removing enrolments is <c>EnrollmentController</c>.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Sequence enrolment")]
public class SequenceEnrollmentController : AppControllerBase
{
    internal const string ControllerMainPath = SequenceController.ControllerMainPath + "/{sequenceId:guid}/enrollment";

    public SequenceEnrollmentController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpPost]
    [HasPermission(PermissionConstants.EnrollProspects)]
    [SwaggerOperation(Summary = "Enrols prospects in a sequence (at most 200) and reports the result per prospect; consent is not checked here, the send gate checks it at each step")]
    public async Task<ActionResult<ListItemsModel<EnrollmentResultModel>>> Create([FromRoute, Required] Guid sequenceId, [FromBody, Required] EnrollProspectsModel model)
        => CreatedBody(await _mediator.Send(new EnrollEnrollmentCommand(sequenceId, model)));
}
