using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.RecurringJobs;

/// <summary>
/// The shared behaviour of a recurring job: one DI scope per run, one run at a time, and no exception ever escapes.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why not a scheduler package.</b> The design names a <c>RecurringJobBase</c> from the reference app; that code was not available
/// here, and a Hangfire-style package would be an unverifiable addition. This is the smallest thing that works: a timer in the
/// host (<c>PeriodicTimer</c> in a <c>BackgroundService</c>) and this base for what each job does. If the reference app base is
/// adopted later, only the host and this class change; the jobs and <c>DispatchDueSteps</c> do not.
/// </para>
/// <para>
/// A run that starts while the previous one is still going is skipped, not queued: a slow batch must not pile up behind itself.
/// Jobs are singletons; everything scoped is resolved from the scope passed to <see cref="Execute"/>.
/// </para>
/// </remarks>
public abstract class RecurringJobBase : LoggerContainer, IRecurringJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SemaphoreSlim _running = new(1, 1);

    protected RecurringJobBase(ILoggerFactory loggerFactory, IServiceScopeFactory scopeFactory)
        : base(loggerFactory)
    {
        _scopeFactory = scopeFactory.ThrowIfArgumentNull();
    }

    public abstract string Name { get; }

    public abstract TimeSpan Interval { get; }

    public async Task Run(CancellationToken cancellationToken)
    {
        if (!await _running.WaitAsync(0, CancellationToken.None))
        {
            _logger.LogWarning("Recurring job {Job} is still running; this run was skipped", Name);
            return;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            await Execute(scope.ServiceProvider, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The host is stopping. Not an error.
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Recurring job {Job} failed", Name);
        }
        finally
        {
            _running.Release();
        }
    }

    /// <summary>The work of one run. <paramref name="services"/> is a fresh scope, disposed when this returns.</summary>
    protected abstract Task Execute(IServiceProvider services, CancellationToken cancellationToken);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _running.Dispose();
        base.Dispose(disposing);
    }
}
