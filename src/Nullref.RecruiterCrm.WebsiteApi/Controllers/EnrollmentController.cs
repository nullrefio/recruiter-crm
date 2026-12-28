using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>
/// A prospect's place in a sequence. Removing is recorded as a completed enrolment with the reason "Removed by ..."; there is no
/// separate removed status.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Enrolments")]
public class EnrollmentController : AppControllerBase
{
    internal const string ControllerMainPath = "enrollment";
    internal const string EnrollmentIdPath = "{enrollmentId:guid}";
    internal const string PausePath = EnrollmentIdPath + "/pause";
    internal const string ResumePath = EnrollmentIdPath + "/resume";
    internal const string RemovePath = EnrollmentIdPath + "/remove";

    public EnrollmentController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewSequences)]
    [SwaggerOperation(Summary = "Lists enrolments the caller may see (through the prospects they can see), filterable by sequence, prospect and status")]
    public async Task<ActionResult<PaginatedResponseModel<EnrollmentModel>>> Get([FromQuery, Required] EnrollmentListQueryModel query)
        => Ok(await _mediator.Send(new GetEnrollmentQuery(query)));

    [HttpGet(EnrollmentIdPath)]
    [HasPermission(PermissionConstants.ViewSequences)]
    [SwaggerOperation(Summary = "Gets one enrolment (404 when its prospect is not one the caller may see)")]
    public async Task<ActionResult<EnrollmentModel>> GetEnrollment([FromRoute, Required] Guid enrollmentId)
        => Ok(await _mediator.Send(new FindEnrollmentQuery(enrollmentId)));

    [HttpPost(PausePath)]
    [HasPermission(PermissionConstants.EnrollProspects)]
    [SwaggerOperation(Summary = "Pauses an active enrolment, keeping its place")]
    public async Task<ActionResult<EnrollmentModel>> ExecutePause([FromRoute, Required] Guid enrollmentId)
        => Ok(await _mediator.Send(new PauseEnrollmentCommand(enrollmentId)));

    [HttpPost(ResumePath)]
    [HasPermission(PermissionConstants.EnrollProspects)]
    [SwaggerOperation(Summary = "Resumes a paused enrolment; a step that fell due while paused goes out when its send window next allows")]
    public async Task<ActionResult<EnrollmentModel>> ExecuteResume([FromRoute, Required] Guid enrollmentId)
        => Ok(await _mediator.Send(new ResumeEnrollmentCommand(enrollmentId)));

    [HttpPost(RemovePath)]
    [HasPermission(PermissionConstants.EnrollProspects)]
    [SwaggerOperation(Summary = "Takes a prospect out of the sequence; recorded as completed with the reason, and no further step is sent")]
    public async Task<ActionResult<EnrollmentModel>> ExecuteRemove([FromRoute, Required] Guid enrollmentId)
        => Ok(await _mediator.Send(new RemoveEnrollmentCommand(enrollmentId)));
}
