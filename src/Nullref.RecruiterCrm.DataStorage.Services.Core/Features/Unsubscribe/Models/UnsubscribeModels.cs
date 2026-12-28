using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Unsubscribe.Models;

/// <summary>
/// What the unsubscribe page shows before the person confirms. <b>The same for every token</b>, valid or not (standards.md section 21): it never
/// names an address, a prospect or a sender, so it cannot be used to find out whether a link is genuine.
/// </summary>
[ReadOnly(true)]
public class UnsubscribeInfoModel : AbstractValidatableModel, IModel
{
    public const int MaxMessageLength = 300;

    [Required, MaxLength(MaxMessageLength)]
    public string Message { get; internal set; } = string.Empty;

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Message;
}

/// <summary>The answer to an unsubscribe request. <b>The same for every token</b>, valid or not.</summary>
[ReadOnly(true)]
public class UnsubscribeResultModel : AbstractValidatableModel, IModel
{
    public const int MaxMessageLength = 300;

    [Required, MaxLength(MaxMessageLength)]
    public string Message { get; internal set; } = string.Empty;

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Message;
}
