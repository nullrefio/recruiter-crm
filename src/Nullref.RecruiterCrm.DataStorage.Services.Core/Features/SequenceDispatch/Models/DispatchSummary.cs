namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.SequenceDispatch.Models;

/// <summary>
/// What one <c>DispatchDueSteps</c> run did, in counts. Logged by the recurring job; returned so a test (or a future "run now"
/// button) can see it. Not an API model.
/// </summary>
public sealed class DispatchSummary
{
    /// <summary>Enrolments that were due and looked at.</summary>
    public int Examined { get; set; }

    /// <summary>Steps handed to a sender. With both switches off this counts steps the log-only sender recorded.</summary>
    public int Sent { get; set; }

    /// <summary>Steps skipped because the contact check said no. Each has a Blocked message and an activity.</summary>
    public int Skipped { get; set; }

    /// <summary>Enrolments pushed to a later time: outside the send window or quiet hours, or the sequence or template is switched off.</summary>
    public int Deferred { get; set; }

    /// <summary>Steps whose send failed and will be tried again later.</summary>
    public int Failed { get; set; }

    /// <summary>Enrolments paused for a person to look at: too many failures, or a send whose outcome is unknown.</summary>
    public int Paused { get; set; }

    /// <summary>Enrolments that ended in this run (the last step was sent or skipped, or the prospect became do-not-contact).</summary>
    public int Ended { get; set; }

    /// <summary>Enrolments that raised an unexpected error. They are left as they were and tried again on the next run.</summary>
    public int Errors { get; set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString()
        => $"examined {Examined}, sent {Sent}, skipped {Skipped}, deferred {Deferred}, failed {Failed}, paused {Paused}, ended {Ended}, errors {Errors}";
}
