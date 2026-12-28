namespace Nullref.RecruiterCrm.Domain.Types;

/// <summary>
/// How far the push of a <see cref="Handoff"/> to HireHub has got.
/// </summary>
public enum HandoffSyncStatusConstants
{
    /// <summary>Not set.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set.")]
    Unknown = 0,

    /// <summary>Waiting for the background push.</summary>
    [Display(Name = "Queued")]
    [Description("Waiting for the background push.")]
    Queued = 1,

    /// <summary>HireHub accepted the candidate.</summary>
    [Display(Name = "Synced")]
    [Description("HireHub accepted the candidate.")]
    Synced = 2,

    /// <summary>The push failed. See the error column.</summary>
    [Display(Name = "Failed")]
    [Description("The push failed. See the error column.")]
    Failed = 3,
}
