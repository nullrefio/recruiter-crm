using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;

/// <summary>A merge field the editor offers, as <c>{{name}}</c>.</summary>
[ReadOnly(true)]
public class MergeFieldModel : AbstractValidatableModel, IModel
{
    [Required, MaxLength(50)]
    public string Name { get; internal set; } = string.Empty;

    [Required, MaxLength(300)]
    public string Description { get; internal set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Example { get; internal set; } = string.Empty;

    /// <summary>What it becomes when the prospect has no value.</summary>
    [Required, MaxLength(100)]
    public string Fallback { get; internal set; } = string.Empty;

    /// <summary>True for the fields only an email can use.</summary>
    [Required]
    public bool EmailOnly { get; internal set; }
}
