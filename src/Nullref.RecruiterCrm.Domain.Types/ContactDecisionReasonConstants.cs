namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Why the CanContact gate answered as it did. The gate returns one of these with every answer so a caller (the outbox, the
/// prospect screen) can say what to fix, never a bare yes or no.
/// </summary>
public enum ContactDecisionReasonConstants
{
    /// <summary>Not set. The gate never returns this.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>Every check passed.</summary>
    [Display(Name = "Allowed")]
    [Description("Every check passed.")]
    Allowed = 1,

    /// <summary>The prospect is in the Do not contact stage.</summary>
    [Display(Name = "Do not contact")]
    [Description("The prospect is marked do not contact.")]
    DoNotContactStage = 2,

    /// <summary>The prospect has no contact point of the type the channel needs.</summary>
    [Display(Name = "No contact point")]
    [Description("The prospect has no email address or phone number for that channel.")]
    NoContactPoint = 3,

    /// <summary>Every candidate contact point is flagged inactive (bounced, wrong number).</summary>
    [Display(Name = "Contact point inactive")]
    [Description("The contact point is marked inactive.")]
    ContactPointInactive = 4,

    /// <summary>The only phone is a practice line, which is never texted (decision D6).</summary>
    [Display(Name = "Practice line cannot be texted")]
    [Description("A practice line is never texted.")]
    PracticeLineNotTextable = 5,

    /// <summary>The value is on the global suppression list.</summary>
    [Display(Name = "Suppressed")]
    [Description("The address or number is on the do-not-contact list.")]
    Suppressed = 6,

    /// <summary>No consent has been recorded for that contact point and channel.</summary>
    [Display(Name = "No consent")]
    [Description("No consent is recorded for that contact point on that channel.")]
    NoConsent = 7,

    /// <summary>Consent was recorded and later withdrawn.</summary>
    [Display(Name = "Consent withdrawn")]
    [Description("Consent was withdrawn.")]
    ConsentWithdrawn = 8,

    /// <summary>The prospect's time zone is missing or not a known zone, so quiet hours cannot be checked (SMS only).</summary>
    [Display(Name = "Time zone unknown")]
    [Description("The prospect's time zone is not set, so quiet hours cannot be checked.")]
    TimeZoneUnknown = 9,

    /// <summary>It is outside the permitted hours in the prospect's time zone (SMS only).</summary>
    [Display(Name = "Quiet hours")]
    [Description("It is outside 8:00 to 21:00 in the prospect's time zone.")]
    QuietHours = 10,

    /// <summary>The channel is not one the gate covers.</summary>
    [Display(Name = "Unsupported channel")]
    [Description("The gate covers text messages and email only.")]
    UnsupportedChannel = 11,
}
