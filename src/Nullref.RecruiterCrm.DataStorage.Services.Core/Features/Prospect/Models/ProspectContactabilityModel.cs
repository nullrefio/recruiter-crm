using System.ComponentModel;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;

/// <summary>What the contact gate says about a prospect on each channel right now, for the prospect screen.</summary>
[ReadOnly(true)]
public class ProspectContactabilityModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ProspectId { get; internal set; }

    [Required]
    public ContactDecisionModel Sms { get; internal set; } = new();

    [Required]
    public ContactDecisionModel Email { get; internal set; } = new();
}
