using System.Net.Mime;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>
/// The base of every controller (standards.md section 15): the API-wide attributes, the logger and the mediator. An action is one
/// <c>_mediator.Send</c>; controllers never inject a service.
/// </summary>
/// <remarks>
/// <para>
/// <b><c>[Authorize]</c> is on the base</b>, so an action is authenticated unless it opts out with a method-level
/// <c>[AllowAnonymous]</c> (login and the provider endpoints, each also rate-limited). Permissions are a second gate:
/// <c>[HasPermission]</c> or, for the deliberate exceptions, <c>[HasPermissionSkipValidate]</c>.
/// </para>
/// <para>
/// Controllers do not carry a caller id. <c>UserContextMiddleware</c> lifts the bearer token's <c>NameIdentifier</c> claim onto the
/// request's <c>IUserContextService.UserId</c>, and every service reads it from there, so an action passes the route and the body
/// through and nothing else.
/// </para>
/// <para>
/// Classic constructor, not a primary one, as in <c>src/AGENTS.md</c>. (the reference app drops the logger and uses a primary
/// constructor; the standard's version is followed here.)
/// </para>
/// </remarks>
[Authorize]
[ApiController]
[ApiVersion("1")]
[Consumes(MediaTypeNames.Application.Json)]
[Produces(MediaTypeNames.Application.Json)]
[ResponseCache(NoStore = true)]
public abstract class AppControllerBase : ControllerBase
{
    protected readonly ILogger _logger;
    protected readonly IMediator _mediator;

    protected AppControllerBase(ILoggerFactory loggerFactory, IMediator mediator)
    {
        _logger = loggerFactory.ThrowIfArgumentNull().CreateLogger(GetType().Name);
        _mediator = mediator.ThrowIfArgumentNull();
    }

    /// <summary>
    /// A 201 with the new resource as the body. <c>Create</c> actions use it because the response convention documents 201 for them.
    /// (The standard's <c>CreatedAtAction</c> override is not used: no read action returns the same resource at a stable URL that a
    /// <c>Location</c> header could name for every create.)
    /// </summary>
    protected ObjectResult CreatedBody(object value) => StatusCode(StatusCodes.Status201Created, value);
}
