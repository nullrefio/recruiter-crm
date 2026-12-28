namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;

public class CreateSequenceModel : WriteSequenceStepsModelBase
{
    [Required, AutoTrim]
    [MaxLength(DbEntity.Sequence.MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    [AutoTrim]
    [MaxLength(DbEntity.Sequence.MaxLengthValues.Description)]
    public string? Description { get; set; }
}
