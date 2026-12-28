using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>A recruiter's private saved NpiData searches (at most 25 each).</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Saved searches")]
public class SavedSearchController : AppControllerBase
{
    internal const string ControllerMainPath = "saved-search";
    internal const string SavedSearchIdPath = "{savedSearchId:guid}";
    internal const string RunPath = SavedSearchIdPath + "/run";

    public SavedSearchController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet]
    [HasPermission(PermissionConstants.SourceProspects)]
    [SwaggerOperation(Summary = "Lists the caller's saved searches")]
    public async Task<ActionResult<ListItemsModel<SavedSearchModel>>> Get()
        => Ok(await _mediator.Send(new GetSavedSearchQuery()));

    [HttpGet(SavedSearchIdPath)]
    [HasPermission(PermissionConstants.SourceProspects)]
    [SwaggerOperation(Summary = "Gets one of the caller's saved searches (404 for anyone else's)")]
    public async Task<ActionResult<SavedSearchModel>> GetSavedSearch([FromRoute, Required] Guid savedSearchId)
        => Ok(await _mediator.Send(new FindSavedSearchQuery(savedSearchId)));

    [HttpPost]
    [HasPermission(PermissionConstants.SourceProspects)]
    [SwaggerOperation(Summary = "Saves a search (criteria validated like a live search; 422 past 25 saved searches)")]
    public async Task<ActionResult<SavedSearchModel>> Create([FromBody, Required] WriteSavedSearchModel model)
        => CreatedBody(await _mediator.Send(new CreateSavedSearchCommand(model)));

    [HttpPut(SavedSearchIdPath)]
    [HasPermission(PermissionConstants.SourceProspects)]
    [SwaggerOperation(Summary = "Replaces a saved search and clears its last-run figures")]
    public async Task<ActionResult<SavedSearchModel>> Update([FromRoute, Required] Guid savedSearchId, [FromBody, Required] WriteSavedSearchModel model)
        => Ok(await _mediator.Send(new UpdateSavedSearchCommand(savedSearchId, model)));

    [HttpDelete(SavedSearchIdPath)]
    [HasPermission(PermissionConstants.SourceProspects)]
    [SwaggerOperation(Summary = "Deletes a saved search")]
    public async Task<ActionResult> Delete([FromRoute, Required] Guid savedSearchId)
    {
        await _mediator.Send(new DeleteSavedSearchCommand(savedSearchId));
        return NoContent();
    }

    [HttpPost(RunPath)]
    [HasPermission(PermissionConstants.SourceProspects)]
    [SwaggerOperation(Summary = "Runs a saved search against NpiData at the page asked for and stamps its last-run time and result count")]
    public async Task<ActionResult<PaginatedResponseModel<SourcedProviderModel>>> ExecuteRun(
        [FromRoute, Required] Guid savedSearchId,
        [FromQuery, Required] SavedSearchRunModel model)
        => Ok(await _mediator.Send(new RunSavedSearchCommand(savedSearchId, model)));
}
