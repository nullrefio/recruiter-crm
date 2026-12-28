using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;

/// <summary>
/// One row of the outbox: a text or email, outbound or inbound, with how far it got. With the log-only sender this is what
/// the system "sent" and nothing else.
/// </summary>
[ReadOnly(true)]
public class MessageModel : AbstractValidatableModel, IModel
{
    [Required, Sortable(AppendLast = true, MappedField = nameof(DbEntity.Message.Id))]
    public Guid MessageId { get; internal set; }

    [Required]
    public Guid ProspectId { get; internal set; }

    [MaxLength(ModelMaxLengthValues.PersonName)]
    public string ProspectName { get; internal set; } = string.Empty;

    public Guid? ContactPointId { get; internal set; }

    public Guid? EnrollmentId { get; internal set; }

    public Guid? SequenceStepId { get; internal set; }

    [Required, EnumDataType(typeof(ChannelConstants)), Sortable]
    public ChannelConstants Channel { get; internal set; }

    [Required, EnumDataType(typeof(DirectionConstants))]
    public DirectionConstants Direction { get; internal set; }

    [Required, EnumDataType(typeof(MessageStatusConstants)), Sortable]
    public MessageStatusConstants Status { get; internal set; }

    [Required, MaxLength(DbEntity.Message.MaxLengthValues.FromAddress)]
    public string FromAddress { get; internal set; } = string.Empty;

    [Required, MaxLength(DbEntity.Message.MaxLengthValues.ToAddress)]
    public string ToAddress { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Message.MaxLengthValues.Subject)]
    public string? Subject { get; internal set; }

    [Required, MaxLength(ModelMaxLengthValues.UnboundedText)]
    public string Body { get; internal set; } = string.Empty;

    /// <summary>Who handled it: <c>LogOnly</c>, <c>Twilio</c> or <c>SES</c>. Null for a message that was blocked before any sender was involved.</summary>
    [MaxLength(DbEntity.Message.MaxLengthValues.ProviderName)]
    public string? ProviderName { get; internal set; }

    [MaxLength(DbEntity.Message.MaxLengthValues.ProviderMessageId)]
    public string? ProviderMessageId { get; internal set; }

    /// <summary>For a blocked message the contact-check reason (for example <c>NoConsent</c>); for a failed one the provider's code.</summary>
    [MaxLength(DbEntity.Message.MaxLengthValues.ErrorCode)]
    public string? ErrorCode { get; internal set; }

    [MaxLength(DbEntity.Message.MaxLengthValues.ErrorMessage)]
    public string? ErrorMessage { get; internal set; }

    /// <summary>When the row was created (UTC). The outbox sorts by this, newest first.</summary>
    [Required, LocalDateTimeRange]
    [Sortable(IsDefault = true, IsDefaultAsc = false, MappedField = nameof(DbEntity.Message.CreatedTimestamp))]
    public LocalDateTime CreatedTimestamp { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? SentTimestamp { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? DeliveredTimestamp { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? ReceivedTimestamp { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Channel} {Direction} {Status}";
}
