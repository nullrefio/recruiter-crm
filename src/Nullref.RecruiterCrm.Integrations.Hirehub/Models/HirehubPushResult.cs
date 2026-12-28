namespace Nullref.RecruiterCrm.Integrations.Hirehub.Models;

public enum HirehubPushOutcome
{
    /// <summary>HireHub had never seen this candidate and now holds it.</summary>
    Created = 0,

    /// <summary>HireHub already held the candidate and took the new values.</summary>
    Updated = 1,

    /// <summary>HireHub answered but changed nothing: the payload was no newer than what it holds. A repeat push lands here.</summary>
    Unchanged = 2,

    /// <summary>Nothing was sent, on purpose: the integration is off.</summary>
    Skipped = 3,

    /// <summary>The push did not go through. The reason is in <see cref="HirehubPushResult.Message"/>.</summary>
    Failed = 4,
}

/// <summary>
/// What happened to one candidate pushed to HireHub. The gateway never throws at its caller (a hand-off must not fail because an
/// outside system is down), so every outcome, including a failure, comes back as one of these.
/// </summary>
public sealed class HirehubPushResult
{
    public HirehubPushOutcome Outcome { get; init; }

    /// <summary>The caller's own key for the row (<see cref="HirehubCandidate.HandoffId"/>).</summary>
    public Guid EntityId { get; init; }

    /// <summary>The id HireHub knows the candidate by: ours, see <see cref="HirehubExternalId"/>.</summary>
    public string ExternalId { get; init; } = string.Empty;

    /// <summary>HireHub's own id for the candidate, when it answered with one.</summary>
    public Guid? HirehubId { get; init; }

    /// <summary>HireHub's stable machine-readable error code (<c>validation_failed</c>, ...). Match on this, never the text.</summary>
    public string? Code { get; init; }

    public string? Message { get; init; }

    /// <summary>A problem that will hit every record the same way (bad token, inactive client, rate limit): stop the run.</summary>
    public bool IsFatal { get; init; }

    public bool Succeeded => Outcome != HirehubPushOutcome.Failed;

    public static HirehubPushResult Skipped(Guid entityId, string externalId, string message) => new()
    {
        Outcome = HirehubPushOutcome.Skipped,
        EntityId = entityId,
        ExternalId = externalId,
        Message = message,
    };

    public static HirehubPushResult Failed(Guid entityId, string externalId, string message, string? code = null, bool isFatal = false) => new()
    {
        Outcome = HirehubPushOutcome.Failed,
        EntityId = entityId,
        ExternalId = externalId,
        Message = message,
        Code = code,
        IsFatal = isFatal,
    };

    public static HirehubPushResult Sent(Guid entityId, string externalId, Guid? hirehubId, bool created, bool applied) => new()
    {
        Outcome = created ? HirehubPushOutcome.Created : applied ? HirehubPushOutcome.Updated : HirehubPushOutcome.Unchanged,
        EntityId = entityId,
        ExternalId = externalId,
        HirehubId = hirehubId,
    };
}
