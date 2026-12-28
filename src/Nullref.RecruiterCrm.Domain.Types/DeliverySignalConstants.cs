namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Something a provider's delivery report says about the <b>recipient</b>, beyond the message's own status. Read from a Twilio
/// status callback or an SES event and acted on by the delivery-status service. Not stored.
/// </summary>
public enum DeliverySignalConstants
{
    [Display(Name = "None")]
    [Description("Nothing about the recipient. Only the message status changes.")]
    Unknown = 0,

    [Display(Name = "Opted out")]
    [Description("The provider says the recipient has opted out (Twilio error 21610). Treated like a STOP reply.")]
    OptedOut = 1,

    [Display(Name = "Complaint")]
    [Description("The recipient marked the email as spam. Email consent is withdrawn and the address is suppressed.")]
    Complaint = 2,

    [Display(Name = "Hard bounce")]
    [Description("The address permanently cannot receive email. The address is suppressed and the contact point marked inactive.")]
    HardBounce = 3,
}
