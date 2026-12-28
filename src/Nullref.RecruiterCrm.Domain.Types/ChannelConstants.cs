namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// A channel a message can be sent on, and the unit consent is recorded against. Phone calls are activities, not messages, so they are not a channel here.
/// </summary>
public enum ChannelConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>SMS. Requires recorded consent (decision D4).</summary>
    [Display(Name = "Text message")]
    [Description("SMS. Requires recorded consent (decision D4).")]
    Sms = 1,

    /// <summary>Email. Requires an unsubscribe link and the brand's postal address (decision D5).</summary>
    [Display(Name = "Email")]
    [Description("Email. Requires an unsubscribe link and the brand's postal address (decision D5).")]
    Email = 2,
}
