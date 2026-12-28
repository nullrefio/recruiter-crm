namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;

/// <summary>How one delivery attempt ended.</summary>
public enum DeliveryOutcome
{
    /// <summary>The sender accepted it (for the log-only sender: it was recorded in the outbox).</summary>
    Sent = 1,

    /// <summary>The contact check refused it. A <c>Blocked</c> message row records why. Counts as a recorded skip.</summary>
    Blocked = 2,

    /// <summary>Not now: outside the send window or the quiet hours. Nothing was sent; try again at <see cref="DeliveryResult.NotBefore"/>.</summary>
    Deferred = 3,

    /// <summary>The message could not be composed or the sender failed. A <c>Failed</c> message row records why. Not a skip: retry.</summary>
    Failed = 4,
}

/// <summary>
/// What to deliver. Internal plumbing between the dispatcher and <see cref="Services.IMessageDeliveryService"/>, never an
/// API model.
/// </summary>
public sealed class DeliveryRequest
{
    public Guid ProspectId { get; init; }

    public ChannelConstants Channel { get; init; }

    /// <summary>Email only; ignored for a text.</summary>
    public string? SubjectTemplate { get; init; }

    public string BodyTemplate { get; init; } = string.Empty;

    public Guid? EnrollmentId { get; init; }

    public Guid? SequenceStepId { get; init; }

    /// <summary>First local hour (recipient's zone) at which the message may go out.</summary>
    public int WindowStartHour { get; init; } = 0;

    /// <summary>Local hour at which the window closes (exclusive).</summary>
    public int WindowEndHour { get; init; } = 24;

    /// <summary>
    /// A tracked enrolment to hold while the send is in flight: its <c>NextSendTimestamp</c> is pushed out by
    /// <see cref="Services.MessageDeliveryService.LeaseMinutes"/> in the same save as the Queued row, so a second dispatcher (or
    /// the next run after a crash) does not pick the same step up while this one is being sent.
    /// </summary>
    public DbEntity.Enrollment? Lease { get; init; }
}

/// <summary>
/// The result of <see cref="Services.IMessageDeliveryService.Deliver"/>. <b>The context has unsaved changes when this returns</b>
/// (the final message state and its activity); the caller adds its own changes and saves once.
/// </summary>
public sealed class DeliveryResult
{
    public DeliveryOutcome Outcome { get; init; }

    /// <summary>The tracked message row. Null only for <see cref="DeliveryOutcome.Deferred"/> before anything was queued.</summary>
    public DbEntity.Message? Message { get; init; }

    /// <summary>For <see cref="DeliveryOutcome.Deferred"/>: the earliest time worth trying again (UTC).</summary>
    public DateTime? NotBefore { get; init; }

    /// <summary>For <see cref="DeliveryOutcome.Blocked"/> or a deferral by the contact check: which rule said no.</summary>
    public ContactDecisionReasonConstants? Reason { get; init; }

    /// <summary>A sentence for the log and the activity.</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>For <see cref="DeliveryOutcome.Failed"/>: the sender's or the composer's code.</summary>
    public string? ErrorCode { get; init; }
}
