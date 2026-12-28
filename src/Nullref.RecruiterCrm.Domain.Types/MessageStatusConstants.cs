namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// The delivery state of a <see cref="Message"/>.
/// </summary>
public enum MessageStatusConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>Accepted for sending; not yet handed to the provider.</summary>
    [Display(Name = "Queued")]
    [Description("Accepted for sending; not yet handed to the provider.")]
    Queued = 1,

    /// <summary>Handed to the provider (or logged, for the log-only sender).</summary>
    [Display(Name = "Sent")]
    [Description("Handed to the provider (or logged, for the log-only sender).")]
    Sent = 2,

    /// <summary>The provider confirmed delivery.</summary>
    [Display(Name = "Delivered")]
    [Description("The provider confirmed delivery.")]
    Delivered = 3,

    /// <summary>The provider or the carrier rejected it. See the error columns.</summary>
    [Display(Name = "Failed")]
    [Description("The provider or the carrier rejected it. See the error columns.")]
    Failed = 4,

    /// <summary>An inbound message.</summary>
    [Display(Name = "Received")]
    [Description("An inbound message.")]
    Received = 5,

    /// <summary>Refused before sending because the CanContact gate said no.</summary>
    [Display(Name = "Blocked")]
    [Description("Refused before sending because the CanContact gate said no.")]
    Blocked = 6,
}
