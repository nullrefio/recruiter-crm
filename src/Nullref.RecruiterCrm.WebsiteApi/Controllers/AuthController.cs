using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Commands;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Queries;
using Nullref.RecruiterCrm.WebsiteApi.Attributes;
using Nullref.RecruiterCrm.WebsiteApi.ServiceInstallers;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>
/// Sign in, the signed-in user and the password. These are the deliberate <c>[HasPermissionSkipValidate]</c> actions (standards.md
/// section 15): login runs before there is a caller to check, and "me" and the password change need only a signed-in user, whatever
/// the role. Login is the one anonymous API route and is rate-limited (the <c>login</c> policy).
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Sign in")]
public class AuthController : AppControllerBase
{
    internal const string ControllerMainPath = "auth";
    internal const string LoginPath = "login";
    internal const string MePath = "me";
    internal const string PasswordPath = "password";

    public AuthController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    [HttpPost(LoginPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimiterInstaller.LoginPolicy)]
    [SwaggerOperation(Summary = "Signs in with email and password and returns a bearer token (401 for any wrong detail, without saying which)")]
    public async Task<ActionResult<TokenResultModel>> ExecuteLogin([FromBody, Required] LoginModel model)
        => Ok(await _mediator.Send(new LoginAuthCommand(model)));

    [HttpGet(MePath)]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "Gets the signed-in user: name, role, team, time zone and the permissions the role holds (read from the database, not the token)")]
    public async Task<ActionResult<CurrentUserModel>> GetMe()
        => Ok(await _mediator.Send(new GetProfileAuthQuery()));

    [HttpPut(PasswordPath)]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "Changes the signed-in user's password; needs the current one (422 when it is wrong or the new one breaks the password policy)")]
    public async Task<ActionResult> UpdateNoReturnPassword([FromBody, Required] ChangePasswordModel model)
    {
        await _mediator.Send(new ChangePasswordAuthCommand(model));
        return NoContent();
    }
}
