using System.Net.Mime;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Unsubscribe.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Unsubscribe.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Nullref.RecruiterCrm.WebsiteApi.Pages;
using Nullref.RecruiterCrm.WebsiteApi.ServiceInstallers;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>
/// The unsubscribe link every email carries: <c>{Messaging:PublicBaseUrl}/unsubscribe/{token}</c>. <b>Outside <c>/api</c> on purpose</b>
/// (the link is printed in emails and must not carry a version), and a deliberate exception to the controller rules like
/// <c>WebhookController</c>: anonymous (the signed token is the authority), <c>[HasPermissionSkipValidate]</c>, rate-limited with the
/// <c>unsubscribe</c> policy, hidden from Swagger.
/// </summary>
/// <remarks>
/// <para>
/// <b><c>GET</c> changes nothing</b>: a link scanner or a mail client's preview that fetches the link must not unsubscribe anyone, so
/// it only shows a page with a button. <b><c>POST</c></b> is the button and also the RFC 8058 one-click post a mail client sends by
/// itself (<c>List-Unsubscribe=One-Click</c>, form-encoded): it needs no cookie and no CSRF token, because the token in the address is
/// the whole authority and the action can only withdraw that one address's email consent. Both answer 200 with the same text for a
/// good, a bad and a repeated token.
/// </para>
/// </remarks>
[Route(ControllerMainPath)]
[ApiExplorerSettings(IgnoreApi = true)]
[SwaggerTag("Unsubscribe")]
public class UnsubscribeController : AppControllerBase
{
    internal const string ControllerMainPath = "unsubscribe";
    internal const string TokenPath = "{token:maxlength(512)}";

    public UnsubscribeController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpGet(TokenPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimiterInstaller.UnsubscribePolicy)]
    [Produces(MediaTypeNames.Text.Html)]
    [SwaggerOperation(Summary = "The page the unsubscribe link opens: a sentence and a button. Changes nothing, and is the same for every token")]
    public async Task<ActionResult> GetUnsubscribe([FromRoute, Required] string token)
    {
        var info = await _mediator.Send(new GetUnsubscribeQuery(token));
        return Content(UnsubscribePage.Confirm(info.Message, token), MediaTypeNames.Text.Html);
    }

    [HttpPost(TokenPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimiterInstaller.UnsubscribePolicy)]
    [Consumes("application/x-www-form-urlencoded", MediaTypeNames.Text.Plain, MediaTypeNames.Application.Json)]
    [Produces(MediaTypeNames.Text.Html)]
    [SwaggerOperation(Summary = "Unsubscribes the email address the token names (the button on the page, and the one-click post a mail client sends); the same 200 answer for a good, a bad and a repeated token")]
    public async Task<ActionResult> ExecuteUnsubscribe([FromRoute, Required] string token)
    {
        var result = await _mediator.Send(new ExecuteUnsubscribeCommand(token));
        return Content(UnsubscribePage.Done(result.Message), MediaTypeNames.Text.Html);
    }
}
