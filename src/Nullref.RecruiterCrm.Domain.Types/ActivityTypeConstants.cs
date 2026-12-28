namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// The kind of an <see cref="Activity"/>.
/// </summary>
public enum ActivityTypeConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>A phone call.</summary>
    [Display(Name = "Call")]
    [Description("A phone call.")]
    Call = 1,

    /// <summary>An email.</summary>
    [Display(Name = "Email")]
    [Description("An email.")]
    Email = 2,

    /// <summary>An SMS.</summary>
    [Display(Name = "Text message")]
    [Description("An SMS.")]
    Text = 3,

    /// <summary>A note with no contact.</summary>
    [Display(Name = "Note")]
    [Description("A note with no contact.")]
    Note = 4,

    /// <summary>A scheduled meeting.</summary>
    [Display(Name = "Meeting")]
    [Description("A scheduled meeting.")]
    Meeting = 5,
}
