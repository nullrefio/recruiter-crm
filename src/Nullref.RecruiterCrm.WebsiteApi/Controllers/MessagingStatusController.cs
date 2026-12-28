using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>The sending kill switches, for the admin screen and the footer every page carries. Read-only: they are changed in configuration.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Messaging status")]
public class MessagingStatusController : AppControllerBase
{
    internal const string ControllerMainPath = "messaging-status";

    public MessagingStatusController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "Says whether texts and email are really being sent or only logged to the outbox, and which provider settings are complete (any signed-in user; no secret in the answer)")]
    public async Task<ActionResult<MessagingStatusModel>> Get()
        => Ok(await _mediator.Send(new GetStatusMessagingStatusQuery()));
}
