using Microsoft.Extensions.Logging;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.SequenceDispatch.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.SequenceDispatch.Services;

public interface ISequenceDispatchService
{
    /// <summary>
    /// Sends every sequence step that is due. Safe to call at any time and as often as you like: a step that was handled is no longer
    /// due, so a second call straight after does nothing. Never throws for a refusal, a failed send or one bad enrolment.
    /// </summary>
    Task<DispatchSummary> DispatchDueSteps();
}

/// <summary>
/// The sequence dispatcher (decision D7): finds the enrolments whose next step is due and sends each through
/// <see cref="IMessageDeliveryService"/>, then moves the enrolment on. A plain method, called by <c>SequenceDispatchJob</c> every
/// five minutes and callable by a test or an operator directly.
/// </summary>
/// <remarks>
/// <para>
/// <b>No caller.</b> It runs with nobody signed in, so it reads no <c>IUserContextService</c> and calls no caller-scoped service
/// (standards.md section 13). Every send goes through the delivery service, hence through the contact gate.
/// </para>
/// <para>
/// <b>What moves an enrolment, and what does not.</b> The enrolment advances (to the next step, or to Completed after the last)
/// only when the step was <b>sent</b> or <b>skipped with a recorded reason</b> (a Blocked message and an activity). A failed
/// send does not advance it: it is retried after a growing delay, and after <see cref="MaxAttempts"/> failures the enrolment is
/// <b>paused</b> with the reason in its stopped-reason column, for a recruiter to look at and resume. A step that is only "not
/// now" (outside the send window, quiet hours) moves the due time and nothing else; no message is written for it.
/// </para>
/// <para>
/// <b>Prospects in the Do not contact stage</b> end their enrolments (StoppedByOptOut) the first time a step is refused for that
/// reason, instead of skipping every remaining step one by one.
/// </para>
/// <para>
/// <b>Idempotent.</b> The result of a step (message, activity, enrolment change) is saved together, so a second run finds the
/// enrolment no longer due. A send in flight leaves a Queued row and pushes the due time ten minutes out; if a run is killed
/// mid-send, the row is still Queued when the lease expires, and the next run does <b>not</b> send again: it marks that row
/// Failed ("Interrupted"), pauses the enrolment and says the message may or may not have gone. At-most-once beats a duplicate
/// text. Overlapping runs inside one process are prevented by the job; two processes are covered only by the lease, so run one API instance.
/// </para>
/// <para>
/// <b>A switched-off sequence or template holds the enrolment</b> (due time pushed an hour at a time) instead of failing it, so
/// switching it back on resumes everything. The prospect's stage is not changed by a send; moving New to Contacted stays a
/// recruiter's decision.
/// </para>
/// </remarks>
[ScopedLifetime]
public class SequenceDispatchService : ServiceBase, ISequenceDispatchService
{
    /// <summary>Failures of one step before the enrolment is paused.</summary>
    public const int MaxAttempts = 3;

    /// <summary>The wait after a failed attempt is this many minutes times the number of failures so far.</summary>
    public const int RetryDelayMinutes = 30;

    /// <summary>How long a switched-off sequence or template holds an enrolment before it is looked at again.</summary>
    public const int HoldMinutes = 60;

    /// <summary>The shortest deferral, so an enrolment can never be picked up twice in one run.</summary>
    public const int MinimumDeferralMinutes = 1;

    private readonly IMessageDeliveryService _delivery;
    private readonly MessagingSettings _settings;

    public SequenceDispatchService(IServiceConfiguration serviceConfiguration, IMessageDeliveryService delivery, MessagingSettings settings)
        : base(serviceConfiguration)
    {
        _delivery = delivery.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task<DispatchSummary> DispatchDueSteps()
    {
        var now = _dateService.CurrentDate;
        var batchSize = Math.Clamp(_settings.DispatchBatchSize, 1, MessagingSettings.MaxDispatchBatchSize);

        var dueIds = await _context.Enrollment
            .AsNoTracking()
            .Where(x => x.Status == EnrollmentStatusConstants.Active && x.NextSendTimestamp != null && x.NextSendTimestamp <= now)
            .OrderBy(x => x.NextSendTimestamp)
            .ThenBy(x => x.Id)
            .Select(x => x.Id)
            .Take(batchSize)
            .ToListAsync();

        var summary = new DispatchSummary { Examined = dueIds.Count };

        foreach (var enrollmentId in dueIds)
        {
            try
            {
                await DispatchOne(enrollmentId, summary);
            }
            catch (Exception exception)
            {
                // One bad enrolment must not stop the rest. Whatever it half-changed is thrown away and it is left due.
                _logger.LogError(exception, "Dispatching enrolment {EnrollmentId} failed", enrollmentId);
                _context.ChangeTracker.Clear();
                summary.Errors++;
            }
        }

        if (summary.Examined > 0)
            _logger.LogInformation("Sequence dispatch: {Summary}", summary);

        return summary;
    }

    private async Task DispatchOne(Guid enrollmentId, DispatchSummary summary)
    {
        var now = _dateService.CurrentDate;

        var enrollment = await _context.Enrollment
            .Include(x => x.Sequence)
            .FirstOrDefaultAsync(x => x.Id == enrollmentId);

        // Re-check what the first query saw: it may have changed since (paused, removed, already handled).
        if (enrollment is null
            || enrollment.Status != EnrollmentStatusConstants.Active
            || enrollment.NextSendTimestamp is null
            || enrollment.NextSendTimestamp > now)
            return;

        var steps = await _context.SequenceStep
            .Include(x => x.MessageTemplate)
            .Where(x => x.SequenceId == enrollment.SequenceId)
            .OrderBy(x => x.StepNumber)
            .ToListAsync();

        var step = steps.FirstOrDefault(x => x.StepNumber > enrollment.CurrentStepNumber);
        if (step is null)
        {
            End(enrollment, EnrollmentStatusConstants.Completed, null, now);
            await _context.SaveChangesAsync();
            summary.Ended++;
            return;
        }

        if (!enrollment.Sequence.IsActive || !step.MessageTemplate.IsActive)
        {
            enrollment.NextSendTimestamp = now.AddMinutes(HoldMinutes);
            await _context.SaveChangesAsync();
            summary.Deferred++;
            return;
        }

        // A Queued row for this step that is still here means an earlier run died between queueing and recording the result.
        var stale = await _context.Message
            .Where(x => x.EnrollmentId == enrollment.Id && x.SequenceStepId == step.Id && x.Status == MessageStatusConstants.Queued)
            .ToListAsync();
        if (stale.Count > 0)
        {
            foreach (var message in stale)
            {
                message.Status = MessageStatusConstants.Failed;
                message.ErrorCode = "Interrupted";
                message.ErrorMessage = "The system stopped while this message was being sent; it may or may not have gone.";
                _context.Activity.Add(message.ToActivity(now, "Failed: Interrupted"));
            }

            Pause(enrollment, $"Step {step.StepNumber} may or may not have been sent. Check the outbox, then resume.", now);
            await _context.SaveChangesAsync();
            summary.Paused++;
            return;
        }

        var result = await _delivery.Deliver(new DeliveryRequest
        {
            ProspectId = enrollment.ProspectId,
            Channel = step.Channel,
            SubjectTemplate = step.MessageTemplate.Subject,
            BodyTemplate = step.MessageTemplate.Body,
            EnrollmentId = enrollment.Id,
            SequenceStepId = step.Id,
            WindowStartHour = step.SendWindowStartHour,
            WindowEndHour = step.SendWindowEndHour,
            Lease = enrollment,
        });

        // The clock again: a send takes real time, and the next step's delay counts from when this one went.
        now = _dateService.CurrentDate;

        switch (result.Outcome)
        {
            case DeliveryOutcome.Sent:
                Advance(enrollment, steps, step, now, summary);
                summary.Sent++;
                break;

            case DeliveryOutcome.Blocked when result.Reason == ContactDecisionReasonConstants.DoNotContactStage:
                End(enrollment, EnrollmentStatusConstants.StoppedByOptOut, "The prospect is marked do not contact.", now);
                summary.Skipped++;
                summary.Ended++;
                break;

            case DeliveryOutcome.Blocked:
                Advance(enrollment, steps, step, now, summary);
                summary.Skipped++;
                break;

            case DeliveryOutcome.Deferred:
                enrollment.NextSendTimestamp = Later(result.NotBefore, now);
                summary.Deferred++;
                break;

            default:
                await RecordFailure(enrollment, step, result, now, summary);
                break;
        }

        await _context.SaveChangesAsync();
    }

    // --------------------------------------------------------------------------------------- state changes

    /// <summary>The step is done (sent or skipped): the enrolment moves to the next step, or completes after the last.</summary>
    private static void Advance(DbEntity.Enrollment enrollment, List<DbEntity.SequenceStep> steps, DbEntity.SequenceStep done, DateTime now, DispatchSummary summary)
    {
        enrollment.CurrentStepNumber = done.StepNumber;

        var next = steps.FirstOrDefault(x => x.StepNumber > done.StepNumber);
        if (next is null)
        {
            End(enrollment, EnrollmentStatusConstants.Completed, null, now);
            summary.Ended++;
            return;
        }

        enrollment.NextSendTimestamp = now.AddHours(next.DelayHours);
    }

    private static void End(DbEntity.Enrollment enrollment, EnrollmentStatusConstants status, string? reason, DateTime now)
    {
        enrollment.Status = status;
        enrollment.NextSendTimestamp = null;
        enrollment.CompletedTimestamp = now;
        enrollment.StoppedReason = Cut(reason, DbEntity.Enrollment.MaxLengthValues.StoppedReason);
    }

    private static void Pause(DbEntity.Enrollment enrollment, string reason, DateTime now)
    {
        enrollment.Status = EnrollmentStatusConstants.Paused;
        enrollment.NextSendTimestamp = now;
        enrollment.StoppedReason = Cut(reason, DbEntity.Enrollment.MaxLengthValues.StoppedReason);
    }

    /// <summary>A failed attempt: retry later, or pause for a person after <see cref="MaxAttempts"/> failures of the same step.</summary>
    private async Task RecordFailure(DbEntity.Enrollment enrollment, DbEntity.SequenceStep step, DeliveryResult result, DateTime now, DispatchSummary summary)
    {
        // The row for this attempt is added but not saved, so the count is the earlier failures; this one makes it one more.
        var earlier = await _context.Message.CountAsync(x =>
            x.EnrollmentId == enrollment.Id && x.SequenceStepId == step.Id && x.Status == MessageStatusConstants.Failed);
        var attempt = earlier + 1;
        summary.Failed++;

        if (attempt % MaxAttempts == 0)
        {
            Pause(enrollment, $"Step {step.StepNumber} failed {attempt} times (last error: {result.ErrorCode ?? "unknown"}). Fix the cause, then resume.", now);
            summary.Paused++;
            return;
        }

        enrollment.NextSendTimestamp = now.AddMinutes(RetryDelayMinutes * attempt);
    }

    /// <summary>A deferral is never in the past or the same minute, so the enrolment cannot be picked up again by this run.</summary>
    private static DateTime Later(DateTime? notBefore, DateTime now)
    {
        var floor = now.AddMinutes(MinimumDeferralMinutes);
        return notBefore is { } t && t > floor ? t : floor;
    }

    private static string? Cut(string? text, int maxLength)
        => text is null || text.Length <= maxLength ? text : text[..maxLength];
}
