using Nullref.RecruiterCrm.DataStorage.Services.Core.RecurringJobs;

namespace Nullref.RecruiterCrm.WebsiteApi.HostedServices;

/// <summary>
/// Runs every registered <see cref="IRecurringJob"/> on its own timer for the life of the host. One
/// <see cref="PeriodicTimer"/> loop per job, so a slow job never delays another.
/// </summary>
/// <remarks>
/// <para>
/// A job runs once shortly after start (after <c>startDelay</c>, to let the host finish starting) and then every
/// <see cref="IRecurringJob.Interval"/>. <see cref="IRecurringJob.Run"/> never throws and skips itself when still busy, so this
/// loop only has to keep time. Set <c>RecurringJobs:Enabled</c> to false to run none (for a host that only serves requests, or a test).
/// </para>
/// <para>
/// <b>Run exactly one API instance.</b> The dispatcher's protection against two processes sending the same step is a ten-minute
/// lease, not a lock.
/// </para>
/// </remarks>
public sealed class RecurringJobWorker : BackgroundService
{
    private readonly IReadOnlyList<IRecurringJob> _jobs;
    private readonly ILogger<RecurringJobWorker> _logger;
    private readonly bool _enabled;
    private readonly TimeSpan _startDelay;

    public RecurringJobWorker(IEnumerable<IRecurringJob> jobs, ILogger<RecurringJobWorker> logger, IConfiguration configuration)
        : this(jobs, logger, !string.Equals(configuration["RecurringJobs:Enabled"], "false", StringComparison.OrdinalIgnoreCase), TimeSpan.FromSeconds(15))
    {
    }

    /// <summary>For tests: whether to run at all, and how long to wait before the first run.</summary>
    internal RecurringJobWorker(IEnumerable<IRecurringJob> jobs, ILogger<RecurringJobWorker> logger, bool enabled, TimeSpan startDelay)
    {
        _jobs = jobs.ToList();
        _logger = logger;
        _enabled = enabled;
        _startDelay = startDelay;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_enabled)
        {
            _logger.LogInformation("Recurring jobs are switched off (RecurringJobs:Enabled=false)");
            return;
        }

        await Task.WhenAll(_jobs.Select(job => Loop(job, stoppingToken)));
    }

    private async Task Loop(IRecurringJob job, CancellationToken stoppingToken)
    {
        try
        {
            if (_startDelay > TimeSpan.Zero)
                await Task.Delay(_startDelay, stoppingToken);

            _logger.LogInformation("Recurring job {Job} starting; every {Interval}", job.Name, job.Interval);

            using var timer = new PeriodicTimer(job.Interval);
            do
            {
                await job.Run(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
        catch (Exception exception)
        {
            // A job's loop must not take the host down. Run() contains its own failures; this is for the timer itself.
            _logger.LogError(exception, "Recurring job {Job} stopped unexpectedly", job.Name);
        }
    }
}
