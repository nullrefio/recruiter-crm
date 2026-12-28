using System.Net.Mime;
using System.Text;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Nullref.RecruiterCrm.WebsiteApi.Exceptions;
using Nullref.RecruiterCrm.WebsiteApi.ServiceInstallers;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>
/// The provider callbacks: Twilio replies and delivery status, and Amazon SNS (SES) events. <b>Deliberate exceptions to the controller
/// rules</b>, recorded in <c>WebsiteApi/AGENTS.md</c>:
/// <list type="bullet">
/// <item>every action is <c>[AllowAnonymous]</c> + <c>[HasPermissionSkipValidate]</c>: there is no signed-in user, and <b>the service is the
/// authentication</b> (it verifies the provider's signature before reading or writing anything);</item>
/// <item>every action is <c>[EnableRateLimiting("webhooks")]</c> and <c>[NoErrorBody]</c> (an error is a bare status code, never a body);</item>
/// <item>the actions take no parameters: the request is read from the raw form or body, because the signature covers exactly what was
/// posted, and binding it first would change it;</item>
/// <item>the controller hides itself from Swagger, so the committed contract (which the website's client is generated from) has no
/// provider endpoints in it.</item>
/// </list>
/// Each action still does one <c>_mediator.Send</c>; the private helpers only turn the HTTP request into the service's own model.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[ApiExplorerSettings(IgnoreApi = true)]
[SwaggerTag("Provider webhooks")]
public class WebhookController : AppControllerBase
{
    internal const string ControllerMainPath = "webhook";
    internal const string TwilioInboundPath = "twilio/inbound";
    internal const string TwilioStatusPath = "twilio/status";
    internal const string SesPath = "ses";

    private const string FormContentType = "application/x-www-form-urlencoded";

    /// <summary>A Twilio form is a few dozen short fields; anything near this is not Twilio.</summary>
    private const int TwilioMaxBodyBytes = 64 * 1024;

    /// <summary>The model caps the body in characters; UTF-8 needs at most four bytes for each.</summary>
    private const int SnsMaxBodyBytes = SnsMessageVerifier.MaxBodyLength * 4;

    /// <summary>What Twilio is told: an empty TwiML document, meaning "no automatic reply".</summary>
    private const string EmptyTwiml = "<Response/>";

    public WebhookController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpPost(TwilioInboundPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [NoErrorBody]
    [EnableRateLimiting(RateLimiterInstaller.WebhooksPolicy)]
    [RequestSizeLimit(TwilioMaxBodyBytes)]
    [Consumes(FormContentType)]
    [Produces(MediaTypeNames.Text.Xml)]
    [SwaggerOperation(Summary = "Twilio: a text a prospect sent us. Verifies X-Twilio-Signature against Messaging:Twilio:InboundUrl, then records the reply or applies a STOP (403 without a body for anything unverified)")]
    public async Task<ActionResult> ExecuteTwilioReply()
    {
        await _mediator.Send(new ReceiveTwilioReplyInboundWebhookCommand(await ReadTwilioForm()));
        return Content(EmptyTwiml, MediaTypeNames.Text.Xml);
    }

    [HttpPost(TwilioStatusPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [NoErrorBody]
    [EnableRateLimiting(RateLimiterInstaller.WebhooksPolicy)]
    [RequestSizeLimit(TwilioMaxBodyBytes)]
    [Consumes(FormContentType)]
    [Produces(MediaTypeNames.Text.Xml)]
    [SwaggerOperation(Summary = "Twilio: a delivery-status callback. Verifies X-Twilio-Signature against Messaging:Twilio:StatusCallbackUrl, then moves the message's status forward (403 without a body for anything unverified)")]
    public async Task<ActionResult> ExecuteTwilioStatus()
    {
        await _mediator.Send(new ReceiveTwilioStatusInboundWebhookCommand(await ReadTwilioForm()));
        return Content(EmptyTwiml, MediaTypeNames.Text.Xml);
    }

    [HttpPost(SesPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [NoErrorBody]
    [EnableRateLimiting(RateLimiterInstaller.WebhooksPolicy)]
    [RequestSizeLimit(SnsMaxBodyBytes)]
    [Consumes(MediaTypeNames.Text.Plain, MediaTypeNames.Application.Json)]
    [SwaggerOperation(Summary = "Amazon SNS: an SES delivery, bounce or complaint event, or the subscription confirmation. The raw text/plain body is verified (certificate, signature, topic) before anything is read (403 without a body for anything unverified)")]
    public async Task<ActionResult> ExecuteSes()
    {
        await _mediator.Send(new ReceiveSesInboundWebhookCommand(await ReadSnsBody()));
        return Ok();
    }

    /// <summary>Every posted field, exactly as received (the signature covers them), plus the signature header.</summary>
    private async Task<TwilioWebhookModel> ReadTwilioForm()
    {
        // A request that is not a form cannot be Twilio's. A bare 400 (the body is suppressed), not a 500 from ReadFormAsync.
        if (!Request.HasFormContentType)
            throw new BadRequestException("Not a form post.");

        var form = await Request.ReadFormAsync();
        return new TwilioWebhookModel
        {
            Signature = Request.Headers[TwilioSignatureVerifier.HeaderName].ToString(),
            Form = form.ToDictionary(field => field.Key, field => field.Value.Select(value => value ?? string.Empty).ToArray()),
        };
    }

    /// <summary>The raw body as a string. SNS posts JSON with a <c>text/plain</c> content type, so it is never bound as JSON.</summary>
    private async Task<SnsWebhookModel> ReadSnsBody()
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        return new SnsWebhookModel { Body = await reader.ReadToEndAsync() };
    }
}
