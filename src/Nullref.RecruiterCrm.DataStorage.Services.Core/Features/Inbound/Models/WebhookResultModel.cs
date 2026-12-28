using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;

/// <summary>
/// The answer to a provider whose webhook was accepted (verified). Says what kind of thing happened and nothing about who: no
/// name, number or address, so a replayed or probing request learns nothing.
/// </summary>
[ReadOnly(true)]
public class WebhookResultModel : AbstractValidatableModel, IModel
{
    public const int MaxMessageLength = 200;

    [Required, EnumDataType(typeof(WebhookOutcomeConstants))]
    public WebhookOutcomeConstants Outcome { get; internal set; }

    [Required, MaxLength(MaxMessageLength)]
    public string Message { get; internal set; } = string.Empty;

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Outcome.ToString();
}
