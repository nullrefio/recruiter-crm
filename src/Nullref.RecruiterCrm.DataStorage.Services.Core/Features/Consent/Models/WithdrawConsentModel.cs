namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Models;

public class WithdrawConsentModel : AbstractValidatableModel, IModel
{
    [AutoTrim]
    [MaxLength(DbEntity.ConsentRecord.MaxLengthValues.WithdrawnReason)]
    public string? Reason { get; set; }
}
