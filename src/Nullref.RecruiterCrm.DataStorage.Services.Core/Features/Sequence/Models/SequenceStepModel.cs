using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;

/// <summary>One step of a sequence, with the name of its template.</summary>
[ReadOnly(true)]
public class SequenceStepModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid SequenceStepId { get; internal set; }

    /// <summary>1-based position in the sequence.</summary>
    [Required]
    public int StepNumber { get; internal set; }

    [Required, EnumDataType(typeof(ChannelConstants))]
    public ChannelConstants Channel { get; internal set; }

    [Required]
    public Guid MessageTemplateId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.MessageTemplate.MaxLengthValues.Name)]
    public string MessageTemplateName { get; internal set; } = string.Empty;

    /// <summary>Hours after the previous step was sent (after enrolment, for step 1).</summary>
    [Required]
    public int DelayHours { get; internal set; }

    /// <summary>First local hour, in the recipient's time zone, at which the step may be sent.</summary>
    [Required]
    public int SendWindowStartHour { get; internal set; }

    /// <summary>The local hour at which the window closes (exclusive; 24 is midnight).</summary>
    [Required]
    public int SendWindowEndHour { get; internal set; }
}
