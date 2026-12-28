namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// What a verified provider webhook turned out to be. Returned to the provider's caller and logged; <b>not stored</b>, so there
/// is no database constraint to keep in step.
/// </summary>
public enum WebhookOutcomeConstants
{
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    [Display(Name = "Processed")]
    [Description("The event was applied: a reply, an opt-out or a delivery change was recorded.")]
    Processed = 1,

    [Display(Name = "Duplicate")]
    [Description("A replay of an event already applied. Nothing changed.")]
    Duplicate = 2,

    [Display(Name = "Unmatched")]
    [Description("No message or contact on file matches it. No prospect was created and no follow-up was made.")]
    Unmatched = 3,

    [Display(Name = "Ignored")]
    [Description("A kind of event this system does not act on, or one that could not be read.")]
    Ignored = 4,

    [Display(Name = "Confirmed")]
    [Description("A verified subscription confirmation was accepted.")]
    Confirmed = 5,
}
