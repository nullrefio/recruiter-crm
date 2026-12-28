namespace Nullref.RecruiterCrm.Integrations.Hirehub.Models;

/// <summary>
/// One candidate to push, already mapped and clipped. A plain class so the gateway (and a fake of it) never see an entity.
/// Only these fields leave: HireHub's person is a name, an email and a phone number. Notes, stage, activity and consent never do.
/// </summary>
public sealed class HirehubCandidate
{
    /// <summary>The hand-off row this is for; echoed back on the result.</summary>
    public Guid HandoffId { get; init; }

    public Guid ProspectId { get; init; }

    /// <summary>The prospect's own id in "D" format. HireHub scopes it to this integration client and to candidates.</summary>
    public string ExternalId { get; init; } = string.Empty;

    public string FirstName { get; init; } = string.Empty;

    public string LastName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? Phone { get; init; }

    /// <summary>When the prospect (or the contact details sent) last changed, UTC. HireHub ignores a payload older than what it holds.</summary>
    public DateTime SourceUpdated { get; init; }
}

/// <summary>What one run of the hand-off sync did.</summary>
public sealed class HirehubSyncResult
{
    public int Planned { get; set; }

    public int Created { get; set; }

    public int Updated { get; set; }

    public int Unchanged { get; set; }

    public int Skipped { get; set; }

    public int Failed { get; set; }

    /// <summary>Set when the run stopped early (a fatal error) or never started (integration off).</summary>
    public string? AbortReason { get; private set; }

    public bool Aborted => AbortReason is not null;

    public void Abort(string reason) => AbortReason ??= reason;

    public void Add(HirehubPushResult result)
    {
        switch (result.Outcome)
        {
            case HirehubPushOutcome.Created: Created++; break;
            case HirehubPushOutcome.Updated: Updated++; break;
            case HirehubPushOutcome.Unchanged: Unchanged++; break;
            case HirehubPushOutcome.Skipped: Skipped++; break;
            default: Failed++; break;
        }
    }
}
