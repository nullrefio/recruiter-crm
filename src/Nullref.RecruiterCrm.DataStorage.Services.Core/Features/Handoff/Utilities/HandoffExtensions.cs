using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Utilities;

public static class HandoffExtensions
{
    public const string NoEmailMessage = "A personal email address is needed to hand this prospect off, because HireHub requires one for every candidate. Add one first.";

    public const string DoNotContactMessage = "This prospect is marked do not contact and cannot be handed off.";

    public const string StoppedReason = "Handed off to HireHub";

    public static HandoffModel ToModel(this DbEntity.Handoff item)
        => new()
        {
            HandoffId = item.Id,
            ProspectId = item.ProspectId,
            HandedOffByUserId = item.HandedOffByUserId,
            HandedOffTimestamp = item.HandedOffTimestamp.ToLocalDateTime(),
            SyncStatus = item.SyncStatus,
            HirehubCandidateId = item.HirehubCandidateId,
            SyncAttemptCount = item.SyncAttemptCount,
            LastSyncAttemptTimestamp = item.LastSyncAttemptTimestamp?.ToLocalDateTime(),
            SyncedTimestamp = item.SyncedTimestamp?.ToLocalDateTime(),
            LastError = item.LastError,
        };
}
