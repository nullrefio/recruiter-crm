namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// Where a <see cref="Prospect"/> is in the funnel. Stored as its underlying <c>int</c>, so the numeric values are contractual: append, never renumber.
/// </summary>
public enum ProspectStageConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>Sourced or entered; nobody has made contact yet.</summary>
    [Display(Name = "New")]
    [Description("Sourced or entered; nobody has made contact yet.")]
    New = 1,

    /// <summary>At least one message or call has gone out.</summary>
    [Display(Name = "Contacted")]
    [Description("At least one message or call has gone out.")]
    Contacted = 2,

    /// <summary>The prospect has replied or taken a call.</summary>
    [Display(Name = "Engaged")]
    [Description("The prospect has replied or taken a call.")]
    Engaged = 3,

    /// <summary>The prospect has said they want to hear about roles.</summary>
    [Display(Name = "Interested")]
    [Description("The prospect has said they want to hear about roles.")]
    Interested = 4,

    /// <summary>Sent to HireHub as a candidate.</summary>
    [Display(Name = "Handed off")]
    [Description("Sent to HireHub as a candidate.")]
    HandedOff = 5,

    /// <summary>The prospect declined. Contact may resume later by recruiter choice.</summary>
    [Display(Name = "Not interested")]
    [Description("The prospect declined. Contact may resume later by recruiter choice.")]
    NotInterested = 6,

    /// <summary>The prospect must not be contacted. A terminal state the CanContact gate refuses.</summary>
    [Display(Name = "Do not contact")]
    [Description("The prospect must not be contacted. A terminal state the CanContact gate refuses.")]
    DoNotContact = 7,
}
