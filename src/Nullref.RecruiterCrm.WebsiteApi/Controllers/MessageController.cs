using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>
/// The outbox: every message the pipeline wrote, including the ones the log-only sender "sent" and the ones the gate blocked.
/// Read-only. Scoped to the prospects the caller may see.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Outbox")]
public class MessageController : AppControllerBase
{
    internal const string ControllerMainPath = "message";
    internal const string MessageIdPath = "{messageId:guid}";

    public MessageController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewOutbox)]
    [SwaggerOperation(Summary = "Lists messages, newest first, paged and filterable by channel, direction, status and prospect")]
    public async Task<ActionResult<PaginatedResponseModel<MessageModel>>> Get([FromQuery, Required] MessageListQueryModel query)
        => Ok(await _mediator.Send(new GetMessageQuery(query)));

    [HttpGet(MessageIdPath)]
    [HasPermission(PermissionConstants.ViewOutbox)]
    [SwaggerOperation(Summary = "Gets one message with its body and delivery status (404 when its prospect is not one the caller may see)")]
    public async Task<ActionResult<MessageModel>> GetMessage([FromRoute, Required] Guid messageId)
        => Ok(await _mediator.Send(new FindMessageQuery(messageId)));
}
