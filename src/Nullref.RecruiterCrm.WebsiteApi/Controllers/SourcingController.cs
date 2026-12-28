using MediatR;
using Microsoft.AspNetCore.Mvc;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>Finding clinicians in NpiData and adding the results as prospects.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Sourcing")]
public class SourcingController : AppControllerBase
{
    internal const string ControllerMainPath = "sourcing";
    internal const string SearchPath = "search";
    internal const string ProspectsPath = "prospect";

    public SourcingController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet(SearchPath)]
    [HasPermission(PermissionConstants.SourceProspects)]
    [SwaggerOperation(Summary = "Searches NpiData for clinicians (at least one criterion; a radius needs a ZIP), marking which hits are already prospects")]
    public async Task<ActionResult<PaginatedResponseModel<SourcedProviderModel>>> GetSearch([FromQuery, Required] SourcingSearchQueryModel query)
        => Ok(await _mediator.Send(new SearchSourcingQuery(query)));

    [HttpPost(ProspectsPath)]
    [HasPermission(PermissionConstants.SourceProspects)]
    [SwaggerOperation(Summary = "Adds search results as prospects by NPI (at most 50); the details are re-read from NpiData, and an NPI that is already a prospect is reported, not touched")]
    public async Task<ActionResult<ListItemsModel<SourcedProspectResultModel>>> CreateProspects([FromBody, Required] AddSourcedProspectsModel model)
        => CreatedBody(await _mediator.Send(new AddSourcingCommand(model)));
}
