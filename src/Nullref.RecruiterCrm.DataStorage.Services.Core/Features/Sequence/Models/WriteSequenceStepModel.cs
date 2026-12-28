namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;

/// <summary>
/// One step as a recruiter writes it. The step number is the position in the list (the first is step 1), so the numbers can
/// never skip or repeat.
/// </summary>
public class WriteSequenceStepModel : AbstractValidatableModel, IModel
{
    /// <summary>Ninety days: a longer wait is almost certainly a typing mistake.</summary>
    public const int MaxDelayHours = 24 * 90;

    [Required, EnumDataType(typeof(ChannelConstants))]
    public ChannelConstants Channel { get; set; }

    [Required]
    public Guid MessageTemplateId { get; set; }

    /// <summary>Hours after the previous step was sent (after enrolment, for the first step).</summary>
    [Required, Range(0, MaxDelayHours)]
    public int DelayHours { get; set; }

    /// <summary>First local hour (0 to 23, the recipient's time zone) at which the step may be sent.</summary>
    [Required, Range(0, 23)]
    public int SendWindowStartHour { get; set; } = 9;

    /// <summary>The local hour at which the window closes (1 to 24). It must be after the start.</summary>
    [Required, Range(1, 24)]
    public int SendWindowEndHour { get; set; } = 17;

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (Channel is not (ChannelConstants.Sms or ChannelConstants.Email))
            yield return new ValidationResult("Choose text message or email.", [nameof(Channel)]);

        if (SendWindowEndHour <= SendWindowStartHour)
            yield return new ValidationResult("The send window must close after it opens.", [nameof(SendWindowEndHour)]);

        // A text may only go out between 08:00 and 20:59 local time (QuietHours). A window outside that could never send.
        if (Channel == ChannelConstants.Sms
            && (SendWindowStartHour < QuietHours.FirstAllowedHour || SendWindowEndHour > QuietHours.FirstQuietHour))
            yield return new ValidationResult(
                $"A text message can only be sent between {QuietHours.FirstAllowedHour}:00 and {QuietHours.FirstQuietHour}:00 in the recipient's time zone.",
                [nameof(SendWindowStartHour)]);
    }
}
