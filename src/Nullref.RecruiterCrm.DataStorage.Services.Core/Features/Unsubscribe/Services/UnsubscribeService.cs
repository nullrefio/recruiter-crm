using Microsoft.Extensions.Logging;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Unsubscribe.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Unsubscribe.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Unsubscribe.Services;

public interface IUnsubscribeService
{
    /// <summary>
    /// Anonymous. What the page behind <c>{PublicBaseUrl}/unsubscribe/{token}</c> says before the person confirms. <b>Changes nothing</b> (a link scanner or
    /// a mail client's preview that fetches it must not unsubscribe anyone) and answers the same for every token, so it checks nothing.
    /// </summary>
    [QueryMethod]
    Task<UnsubscribeInfoModel> Get(string token);

    /// <summary>
    /// Anonymous. Unsubscribes the email address the token names: withdraws email consent and adds a suppression in one save. This is the <c>POST</c> the
    /// confirmation page makes <b>and</b> the one-click <c>POST</c> (<c>List-Unsubscribe=One-Click</c>, RFC 8058) a mail client sends on its own. The answer is the
    /// same for a valid and an invalid token, and repeating it changes nothing.
    /// </summary>
    [CommandMethod]
    Task<UnsubscribeResultModel> Execute(string token);
}

/// <summary>
/// The unsubscribe link in every email (decision D5): <c>{PublicBaseUrl}/unsubscribe/{token}</c>, token from <see cref="UnsubscribeToken"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Nothing is revealed.</b> A forged, truncated, expired-key or unknown-contact-point token gets exactly the answer a good one gets (standards.md
/// section 21); the only difference is in the database. The token is verified with <see cref="UnsubscribeToken.TryVerify"/> (constant-time) against
/// <c>Messaging:UnsubscribeSigningKey</c>; when no usable key is configured every request is treated as invalid.
/// </para>
/// <para>
/// <b>Effect of a valid token:</b> every Granted or Pending <i>email</i> consent for every contact point with that address is withdrawn, the address is
/// suppressed (reason Unsubscribed) unless it already is, and a note goes on the prospect's timeline, all in one save. Sequences are <b>not</b> stopped:
/// an unsubscribe is from email, the dispatcher records each remaining email step as skipped (the gate says Suppressed), and a text step the prospect consented to
/// still goes ahead. (A STOP reply to a text, by contrast, stops every enrolment for that number.) A repeat finds nothing left to change and writes nothing.
/// </para>
/// <para>
/// <b>No caller</b> and no permission: the token is the authority. The endpoint must be rate-limited (<c>unsubscribe</c> policy).
/// </para>
/// </remarks>
[ScopedLifetime]
public class UnsubscribeService : ServiceBase, IUnsubscribeService
{
    private readonly IOptOutService _optOut;
    private readonly MessagingSettings _settings;

    public UnsubscribeService(IServiceConfiguration serviceConfiguration, IOptOutService optOut, MessagingSettings settings)
        : base(serviceConfiguration)
    {
        _optOut = optOut.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    public Task<UnsubscribeInfoModel> Get(string token)
        => Task.FromResult(Extensions.ToInfoModel());

    public async Task<UnsubscribeResultModel> Execute(string token)
    {
        if (!UnsubscribeToken.TryVerify(_settings.UnsubscribeSigningKey, token, out var contactPointId))
        {
            _logger.LogInformation("An unsubscribe request was ignored: the token is not valid");
            return Extensions.ToResultModel();
        }

        var point = await _context.ContactPoint
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == contactPointId && x.Type == ContactPointTypeConstants.Email);
        if (point is null)
        {
            _logger.LogInformation("An unsubscribe request was ignored: no such email contact point");
            return Extensions.ToResultModel();
        }

        var result = await _optOut.Apply(new OptOutRequest
        {
            Channel = ChannelConstants.Email,
            Value = point.Value,
            Reason = SuppressionReasonConstants.Unsubscribed,
            Detail = "Used the unsubscribe link in an email.",
            ProspectId = point.ProspectId,
        });

        if (result.Changed)
        {
            _context.Activity.Add(new DbEntity.Activity
            {
                ProspectId = point.ProspectId,
                Type = ActivityTypeConstants.Note,
                Direction = DirectionConstants.Unknown,
                Subject = "Unsubscribed from email",
                Body = "The prospect used the unsubscribe link in an email. Email consent was withdrawn and the address was suppressed.",
                Outcome = "Unsubscribed",
                OccurredTimestamp = _dateService.CurrentDate,
                LoggedByUserId = null,
            });
        }

        await _context.SaveChangesAsync();
        return Extensions.ToResultModel();
    }
}
