using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Models;

/// <summary>One consent event for one contact point on one channel, with its later withdrawal if there was one.</summary>
[ReadOnly(true)]
public class ConsentModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ConsentId { get; internal set; }

    [Required]
    public Guid ProspectId { get; internal set; }

    [Required]
    public Guid ContactPointId { get; internal set; }

    [Required, EnumDataType(typeof(ChannelConstants))]
    public ChannelConstants Channel { get; internal set; }

    [Required, EnumDataType(typeof(ConsentStatusConstants))]
    public ConsentStatusConstants Status { get; internal set; }

    [Required, EnumDataType(typeof(ConsentMethodConstants))]
    public ConsentMethodConstants Method { get; internal set; }

    /// <summary>The exact wording the prospect saw or was read.</summary>
    [Required]
    [MaxLength(RecordConsentModel.MaxWordingLength)]
    public string WordingShown { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.ConsentRecord.MaxLengthValues.EvidenceReference)]
    public string? EvidenceReference { get; internal set; }

    [Required, LocalDateTimeRange]
    public LocalDateTime ConsentTimestamp { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? WithdrawnTimestamp { get; internal set; }

    [MaxLength(DbEntity.ConsentRecord.MaxLengthValues.WithdrawnReason)]
    public string? WithdrawnReason { get; internal set; }

    public Guid? CapturedByUserId { get; internal set; }

    /// <summary>True while this record permits contact: granted and not withdrawn.</summary>
    [Required]
    public bool IsActive { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Channel} {Status}";
}
