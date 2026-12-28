using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;

/// <summary>
/// What the sending switches are right now, for the admin screen and the footer every page carries. Holds no
/// secret and no address: only yes/no answers and a sentence.
/// </summary>
[ReadOnly(true)]
public class MessagingStatusModel : AbstractValidatableModel, IModel
{
    public const int MaxNoticeLength = 300;

    /// <summary><c>Messaging:SmsEnabled</c>. False means texts are logged to the outbox and nothing is sent.</summary>
    [Required]
    public bool SmsEnabled { get; internal set; }

    /// <summary><c>Messaging:EmailEnabled</c>. False means email is logged to the outbox and nothing is sent.</summary>
    [Required]
    public bool EmailEnabled { get; internal set; }

    /// <summary>Who handles texts now: <c>Log only</c> or <c>Twilio</c>.</summary>
    [Required, MaxLength(50)]
    public string SmsProvider { get; internal set; } = string.Empty;

    /// <summary>Who handles email now: <c>Log only</c> or <c>Email provider</c>.</summary>
    [Required, MaxLength(50)]
    public string EmailProvider { get; internal set; } = string.Empty;

    /// <summary>True when Twilio has the account and sender it needs. A switch that is on with this false fails every text.</summary>
    [Required]
    public bool SmsProviderConfigured { get; internal set; }

    /// <summary>True when the email provider has credentials and a sender address.</summary>
    [Required]
    public bool EmailProviderConfigured { get; internal set; }

    /// <summary>True when emails can carry a working unsubscribe link (public address and signing key set).</summary>
    [Required]
    public bool UnsubscribeConfigured { get; internal set; }

    /// <summary>True when a postal address is set that every email can carry.</summary>
    [Required]
    public bool PostalAddressConfigured { get; internal set; }

    /// <summary>A sentence to show: "Messages are logged in the outbox; nothing is sent." and so on.</summary>
    [Required, MaxLength(MaxNoticeLength)]
    public string Notice { get; internal set; } = string.Empty;

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"sms {SmsEnabled}, email {EmailEnabled}";
}
