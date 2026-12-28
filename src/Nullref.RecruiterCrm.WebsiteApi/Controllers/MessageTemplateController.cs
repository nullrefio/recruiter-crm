using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>
/// Message templates for texts and emails. Merge fields (<c>{{first_name}}</c> and so on) are validated when a template is saved, so a stored
/// template always renders. A template is switched off, never deleted.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Message templates")]
public class MessageTemplateController : AppControllerBase
{
    internal const string ControllerMainPath = "message-template";
    internal const string MessageTemplateIdPath = "{messageTemplateId:guid}";
    internal const string MergeFieldPath = "merge-field";
    internal const string PreviewPath = "preview";

    public MessageTemplateController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.ViewTemplates)]
    [SwaggerOperation(Summary = "Lists message templates, paged and filterable by channel and active flag")]
    public async Task<ActionResult<PaginatedResponseModel<MessageTemplateListModel>>> Get([FromQuery, Required] MessageTemplateListQueryModel query)
        => Ok(await _mediator.Send(new GetMessageTemplateQuery(query)));

    [HttpGet(MergeFieldPath)]
    [HasPermission(PermissionConstants.ViewTemplates)]
    [SwaggerOperation(Summary = "Lists the merge fields a template may use, with their fallbacks and which channels allow them")]
    public async Task<ActionResult<ListItemsModel<MergeFieldModel>>> GetMergeFields()
        => Ok(await _mediator.Send(new GetMergeFieldsMessageTemplateQuery()));

    [HttpGet(MessageTemplateIdPath)]
    [HasPermission(PermissionConstants.ViewTemplates)]
    [SwaggerOperation(Summary = "Gets one message template")]
    public async Task<ActionResult<MessageTemplateModel>> GetMessageTemplate([FromRoute, Required] Guid messageTemplateId)
        => Ok(await _mediator.Send(new FindMessageTemplateQuery(messageTemplateId)));

    [HttpPost(PreviewPath)]
    [HasPermission(PermissionConstants.ViewTemplates)]
    [SwaggerOperation(Summary = "Renders unsaved template text with a prospect's values (or the documented samples); the preview shows the template text only, not the unsubscribe footer. Saves nothing")]
    public async Task<ActionResult<MessageTemplatePreviewModel>> ExecutePreview([FromBody, Required] PreviewMessageTemplateModel model)
        => Ok(await _mediator.Send(new PreviewMessageTemplateQuery(model)));

    [HttpPost]
    [HasPermission(PermissionConstants.ManageTemplates)]
    [SwaggerOperation(Summary = "Creates a message template (422 for an unknown merge field or one the channel does not allow; the channel cannot be changed later)")]
    public async Task<ActionResult<MessageTemplateModel>> Create([FromBody, Required] CreateMessageTemplateModel model)
        => CreatedBody(await _mediator.Send(new CreateMessageTemplateCommand(model)));

    [HttpPut(MessageTemplateIdPath)]
    [HasPermission(PermissionConstants.ManageTemplates)]
    [SwaggerOperation(Summary = "Changes a message template, or switches it off (409 while a step of an active sequence uses it)")]
    public async Task<ActionResult<MessageTemplateModel>> Update([FromRoute, Required] Guid messageTemplateId, [FromBody, Required] UpdateMessageTemplateModel model)
        => Ok(await _mediator.Send(new UpdateMessageTemplateCommand(messageTemplateId, model)));
}
