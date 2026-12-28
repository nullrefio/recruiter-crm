using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Models;

/// <summary>A prospect's hand-off to HireHub: when, by whom, and whether HireHub has the candidate yet.</summary>
[ReadOnly(true)]
public class HandoffModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid HandoffId { get; internal set; }

    [Required]
    public Guid ProspectId { get; internal set; }

    [Required]
    public Guid HandedOffByUserId { get; internal set; }

    [Required, LocalDateTimeRange]
    public LocalDateTime HandedOffTimestamp { get; internal set; }

    /// <summary>Queued (waiting to be sent), Synced (HireHub holds the candidate) or Failed (see <see cref="LastError"/>).</summary>
    [Required, EnumDataType(typeof(HandoffSyncStatusConstants))]
    public HandoffSyncStatusConstants SyncStatus { get; internal set; }

    /// <summary>HireHub's own id for the candidate, once it has been sent.</summary>
    [MaxLength(DbEntity.Handoff.MaxLengthValues.HirehubCandidateId)]
    public string? HirehubCandidateId { get; internal set; }

    [Required]
    public int SyncAttemptCount { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? LastSyncAttemptTimestamp { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? SyncedTimestamp { get; internal set; }

    /// <summary>Why the last attempt failed: HireHub's error code and message, or a fixed sentence. Never an exception's text.</summary>
    [MaxLength(DbEntity.Handoff.MaxLengthValues.LastError)]
    public string? LastError { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{ProspectId}: {SyncStatus}";
}
