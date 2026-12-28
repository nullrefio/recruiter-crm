using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Models;

/// <summary>
/// Logs a call, note or meeting a recruiter had with or about a prospect. Emails and texts are not logged by hand: they
/// are written by the messaging pipeline when a message is sent or received, so the timeline never claims a message that
/// did not go through the contact check.
/// </summary>
public class LogActivityModel : AbstractValidatableModel, IModel
{
    /// <summary>A call or meeting longer than a day is a typing mistake.</summary>
    public const int MaxDurationSeconds = 86_400;

    [Required, EnumDataType(typeof(ActivityTypeConstants))]
    public ActivityTypeConstants Type { get; set; }

    /// <summary>Outbound or inbound for a call; <see cref="DirectionConstants.Unknown"/> for a note or meeting.</summary>
    [Required, EnumDataType(typeof(DirectionConstants))]
    public DirectionConstants Direction { get; set; }

    [AutoTrim]
    [MaxLength(DbEntity.Activity.MaxLengthValues.Subject)]
    public string? Subject { get; set; }

    [AutoTrim]
    [MaxLength(ModelMaxLengthValues.UnboundedText)]
    public string? Body { get; set; }

    /// <summary>Free-text result such as "Left voicemail".</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Activity.MaxLengthValues.Outcome)]
    public string? Outcome { get; set; }

    [Range(0, MaxDurationSeconds)]
    public int? DurationSeconds { get; set; }

    /// <summary>When it happened (UTC). Defaults to now; cannot be in the future.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? OccurredTimestamp { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (Type is not (ActivityTypeConstants.Call or ActivityTypeConstants.Note or ActivityTypeConstants.Meeting))
            yield return new ValidationResult("Log a call, a note or a meeting. Emails and texts are recorded when they are sent or received.", [nameof(Type)]);

        if (Type == ActivityTypeConstants.Call && Direction is not (DirectionConstants.Outbound or DirectionConstants.Inbound))
            yield return new ValidationResult("Say whether the call was outbound or inbound.", [nameof(Direction)]);

        if ((Type is ActivityTypeConstants.Note or ActivityTypeConstants.Meeting) && Direction != DirectionConstants.Unknown)
            yield return new ValidationResult("A note or a meeting has no direction.", [nameof(Direction)]);

        if (DurationSeconds is not null && Type == ActivityTypeConstants.Note)
            yield return new ValidationResult("A note has no duration.", [nameof(DurationSeconds)]);

        if (string.IsNullOrWhiteSpace(Subject) && string.IsNullOrWhiteSpace(Body) && string.IsNullOrWhiteSpace(Outcome))
            yield return new ValidationResult("Say what happened: give a subject, some notes or an outcome.", [nameof(Body)]);
    }
}
