using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Utilities;

public static class Extensions
{
    public static ActivityModel ToModel(this DbEntity.Activity item)
        => item.ToModel(null);

    /// <param name="item">The activity.</param>
    /// <param name="loggedByName">The display name of <c>LoggedByUserId</c>, looked up in one batch by the caller (the column is a bare id, not a navigation).</param>
    public static ActivityModel ToModel(this DbEntity.Activity item, string? loggedByName)
        => new()
        {
            ActivityId = item.Id,
            ProspectId = item.ProspectId,
            Type = item.Type,
            Direction = item.Direction,
            Subject = item.Subject,
            Body = item.Body,
            Outcome = item.Outcome,
            DurationSeconds = item.DurationSeconds,
            OccurredTimestamp = item.OccurredTimestamp.ToLocalDateTime(),
            LoggedByUserId = item.LoggedByUserId,
            LoggedByName = loggedByName,
            MessageId = item.MessageId,
        };

    /// <summary>
    /// The activity that records <paramref name="message"/> on the prospect's timeline (every message also
    /// writes an activity). Add it to the same <c>SaveChangesAsync</c> as the message. Written by the system, so
    /// <c>LoggedByUserId</c> stays null.
    /// </summary>
    /// <param name="message">A text or email, outbound or inbound, whatever its status (a blocked or failed message is on the timeline too).</param>
    /// <param name="now">The current time, used when the message has no sent or received time.</param>
    /// <param name="outcome">A short result such as "Sent" or "Blocked: no consent"; cut to the column length.</param>
    public static DbEntity.Activity ToActivity(this DbEntity.Message message, DateTime now, string outcome)
        => new()
        {
            ProspectId = message.ProspectId,
            Type = message.Channel == ChannelConstants.Sms ? ActivityTypeConstants.Text : ActivityTypeConstants.Email,
            Direction = message.Direction,
            Subject = message.Subject,
            Body = message.Body,
            Outcome = Cut(outcome, DbEntity.Activity.MaxLengthValues.Outcome),
            OccurredTimestamp = message.SentTimestamp ?? message.ReceivedTimestamp ?? now,
            LoggedByUserId = null,
            MessageId = message.Id,
        };

    private static string Cut(string text, int maxLength)
        => text.Length <= maxLength ? text : text[..maxLength];
}
