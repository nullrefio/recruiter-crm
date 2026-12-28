namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;

/// <summary>Changes a sequence's name, description or on/off state. The steps have their own action.</summary>
public class UpdateSequenceModel : AbstractValidatableModel, IModel
{
    [Required, AutoTrim]
    [MaxLength(DbEntity.Sequence.MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    [AutoTrim]
    [MaxLength(DbEntity.Sequence.MaxLengthValues.Description)]
    public string? Description { get; set; }

    /// <summary>
    /// False stops the dispatcher sending from this sequence; enrolments are kept and carry on when it is switched back on.
    /// </summary>
    [Required]
    public bool IsActive { get; set; }
}
