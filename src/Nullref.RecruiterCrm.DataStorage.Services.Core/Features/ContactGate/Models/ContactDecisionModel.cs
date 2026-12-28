using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Models;

/// <summary>
/// The CanContact gate's answer: whether a prospect may be contacted on a channel, and if not, which rule said no.
/// Never a bare boolean, so the outbox and the screen can tell a recruiter what to fix.
/// </summary>
[ReadOnly(true)]
public class ContactDecisionModel : AbstractValidatableModel, IModel
{
    [Required]
    public bool Allowed { get; internal set; }

    [Required, EnumDataType(typeof(ContactDecisionReasonConstants))]
    public ContactDecisionReasonConstants Reason { get; internal set; }

    [Required, EnumDataType(typeof(ChannelConstants))]
    public ChannelConstants Channel { get; internal set; }

    /// <summary>
    /// The contact point the answer is about: the one to send to when allowed, otherwise the best candidate that was
    /// refused (null when the prospect has none).
    /// </summary>
    public Guid? ContactPointId { get; internal set; }

    /// <summary>A sentence for a person. Contains no email address or phone number.</summary>
    [Required]
    [MaxLength(MaxMessageLength)]
    public string Message { get; internal set; } = string.Empty;

    public const int MaxMessageLength = 300;

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Channel}: {Reason}";
}
