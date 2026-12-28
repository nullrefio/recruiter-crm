namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;

/// <summary>
/// The text of a template and where it applies, shared by create, update and preview. The content is checked here against
/// the merge-field language (<see cref="MergeFields"/>) so an unknown field is refused when the template is saved, not when
/// a message goes out.
/// </summary>
public abstract class WriteMessageTemplateModelBase : AbstractValidatableModel, IModel
{
    /// <summary>The longest text message. Twilio accepts up to 1,600 characters and splits a long one into segments.</summary>
    public const int MaxSmsBodyLength = 1600;

    /// <summary>The longest email body. Generous, and well under what a provider accepts.</summary>
    public const int MaxEmailBodyLength = 20_000;

    [Required, EnumDataType(typeof(ChannelConstants))]
    public ChannelConstants Channel { get; set; }

    /// <summary>Email only. A text message has no subject.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.MessageTemplate.MaxLengthValues.Subject)]
    public string? Subject { get; set; }

    [Required, AutoTrim]
    [MaxLength(MaxEmailBodyLength)]
    public string Body { get; set; } = string.Empty;

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (Channel is not (ChannelConstants.Sms or ChannelConstants.Email))
        {
            yield return new ValidationResult("Choose text message or email.", [nameof(Channel)]);
            yield break;
        }

        if (Channel == ChannelConstants.Sms)
        {
            if (!string.IsNullOrWhiteSpace(Subject))
                yield return new ValidationResult("A text message has no subject.", [nameof(Subject)]);

            if (Body.Length > MaxSmsBodyLength)
                yield return new ValidationResult($"A text message can be at most {MaxSmsBodyLength} characters.", [nameof(Body)]);
        }
        else if (string.IsNullOrWhiteSpace(Subject))
        {
            yield return new ValidationResult("An email needs a subject.", [nameof(Subject)]);
        }

        foreach (var problem in MergeFields.Problems(Subject, Channel, "The subject"))
            yield return new ValidationResult(problem, [nameof(Subject)]);

        foreach (var problem in MergeFields.Problems(Body, Channel, "The body"))
            yield return new ValidationResult(problem, [nameof(Body)]);
    }
}
