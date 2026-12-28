namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;

public class ReassignProspectModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid OwnerUserId { get; set; }
}
