namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// How a <see cref="ConsentRecord"/> was obtained.
/// </summary>
public enum ConsentMethodConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>The prospect submitted a form that showed the consent wording.</summary>
    [Display(Name = "Web form")]
    [Description("The prospect submitted a form that showed the consent wording.")]
    WebForm = 1,

    /// <summary>A signed or emailed form.</summary>
    [Display(Name = "Written form")]
    [Description("A signed or emailed form.")]
    WrittenForm = 2,

    /// <summary>Given on a call and recorded by the recruiter.</summary>
    [Display(Name = "Verbal")]
    [Description("Given on a call and recorded by the recruiter.")]
    Verbal = 3,

    /// <summary>The prospect texted a keyword such as START.</summary>
    [Display(Name = "Inbound reply")]
    [Description("The prospect texted a keyword such as START.")]
    InboundReply = 4,

    /// <summary>The prospect confirmed through a link in an email.</summary>
    [Display(Name = "Email confirmation")]
    [Description("The prospect confirmed through a link in an email.")]
    EmailConfirmation = 5,
}
