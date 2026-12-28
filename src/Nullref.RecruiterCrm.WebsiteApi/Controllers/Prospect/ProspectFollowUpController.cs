using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Models;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers.Prospect;

/// <summary>Creating a follow-up task against a prospect. Reading and changing tasks is <c>FollowUpController</c>.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Prospect follow-ups")]
public class ProspectFollowUpController : AppControllerBase
{
    internal const string ControllerMainPath = ProspectController.ControllerMainPath + "/{prospectId:guid}/follow-up";

    public ProspectFollowUpController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpPost]
    [HasPermission(PermissionConstants.ManageFollowUps)]
    [SwaggerOperation(Summary = "Creates a follow-up task against a prospect, for the caller or (team leads, admins) another recruiter")]
    public async Task<ActionResult<FollowUpTaskModel>> Create([FromRoute, Required] Guid prospectId, [FromBody, Required] CreateFollowUpTaskModel model)
        => CreatedBody(await _mediator.Send(new CreateFollowUpTaskCommand(prospectId, model)));
}
