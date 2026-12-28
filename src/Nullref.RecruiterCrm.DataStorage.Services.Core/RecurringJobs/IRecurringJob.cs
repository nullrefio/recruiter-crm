namespace Nullref.RecruiterCrm.DataStorage.Services.Core.RecurringJobs;

/// <summary>
/// Something the host runs on a timer. The host (WebsiteApi's <c>RecurringJobWorker</c>) asks every registered job
/// to <see cref="Run"/> every <see cref="Interval"/>; a job does its work inside a fresh DI scope so it gets its own database
/// context, and never throws out of <see cref="Run"/>.
/// </summary>
public interface IRecurringJob
{
    /// <summary>For logs.</summary>
    string Name { get; }

    /// <summary>How long to wait between runs. Read once, when the host starts the job.</summary>
    TimeSpan Interval { get; }

    /// <summary>Runs the job once. Returns promptly, without doing anything, when the previous run is still going. Never throws.</summary>
    Task Run(CancellationToken cancellationToken);
}
