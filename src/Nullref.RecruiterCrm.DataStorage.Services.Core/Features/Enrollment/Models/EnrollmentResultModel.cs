using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Models;

/// <summary>What happened to one prospect in an enrol call. A refusal for one prospect does not stop the others.</summary>
[ReadOnly(true)]
public class EnrollmentResultModel : AbstractValidatableModel, IModel
{
    public const int MaxMessageLength = 200;

    [Required]
    public Guid ProspectId { get; internal set; }

    [Required]
    public bool Enrolled { get; internal set; }

    public Guid? EnrollmentId { get; internal set; }

    [Required]
    [MaxLength(MaxMessageLength)]
    public string Message { get; internal set; } = string.Empty;
}
