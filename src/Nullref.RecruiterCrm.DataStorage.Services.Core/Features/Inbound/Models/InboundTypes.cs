namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;

// Internal plumbing between the inbound services. Plain classes, never API models and never returned from a controller.

/// <summary>An opt-out to apply: withdraw consent, suppress the value and (optionally) stop sequences, all unsaved.</summary>
public sealed class OptOutRequest
{
    public ChannelConstants Channel { get; init; }

    /// <summary>The normalised phone number or email address.</summary>
    public string Value { get; init; } = string.Empty;

    public SuppressionReasonConstants Reason { get; init; }

    /// <summary>A sentence for the suppression row and the consent's withdrawn reason.</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>The prospect it was raised against, if one is known; recorded on the suppression row.</summary>
    public Guid? ProspectId { get; init; }

    /// <summary>Withdraw the Granted (or Pending) consent of every contact point with this value on this channel. Default true.</summary>
    public bool WithdrawConsent { get; init; } = true;

    /// <summary>Stop (<c>StoppedByOptOut</c>) every Active or Paused enrolment of every prospect who has this value.</summary>
    public bool StopEnrollments { get; init; }

    public string EnrollmentStopReason { get; init; } = "Opted out";

    /// <summary>Mark every contact point with this value inactive (a hard bounce).</summary>
    public bool DeactivateContactPoints { get; init; }
}

public sealed class OptOutResult
{
    public int ConsentsWithdrawn { get; set; }

    public bool SuppressionAdded { get; set; }

    public int EnrollmentsStopped { get; set; }

    public int ContactPointsDeactivated { get; set; }

    /// <summary>False for a repeat: nothing was left to change.</summary>
    public bool Changed => ConsentsWithdrawn > 0 || SuppressionAdded || EnrollmentsStopped > 0 || ContactPointsDeactivated > 0;
}

public sealed class InboundMessageResult
{
    public WebhookOutcomeConstants Outcome { get; init; }

    public Guid? ProspectId { get; init; }

    /// <summary>The message was a STOP-style keyword and the opt-out was applied.</summary>
    public bool OptedOut { get; init; }

    public int EnrollmentsStopped { get; init; }

    public bool FollowUpCreated { get; init; }
}

public sealed class DeliveryStatusResult
{
    public WebhookOutcomeConstants Outcome { get; init; }

    /// <summary>The message's status changed.</summary>
    public bool StatusChanged { get; init; }
}
