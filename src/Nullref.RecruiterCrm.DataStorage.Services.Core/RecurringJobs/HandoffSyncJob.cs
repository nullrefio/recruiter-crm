using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nullref.RecruiterCrm.Integrations.Hirehub.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.RecurringJobs;

/// <summary>
/// Runs <see cref="IHirehubHandoffSyncService.SyncQueued"/> every <c>Hirehub:SyncIntervalMinutes</c> (default 5): pushes the hand-offs
/// that <c>HandoffService.HandOff</c> queued. While <c>Hirehub:Enabled</c> is false (the default) it reads nothing and sends nothing,
/// and every hand-off waits as Queued.
/// </summary>
[SingletonLifetime]
public class HandoffSyncJob : RecurringJobBase
{
    private readonly TimeSpan _interval;

    public HandoffSyncJob(ILoggerFactory loggerFactory, IServiceScopeFactory scopeFactory, HirehubSettings settings)
        : base(loggerFactory, scopeFactory)
    {
        _interval = TimeSpan.FromMinutes(settings.ThrowIfArgumentNull().EffectiveIntervalMinutes);
    }

    public override string Name => "HirehubHandoffSync";

    public override TimeSpan Interval => _interval;

    protected override async Task Execute(IServiceProvider services, CancellationToken cancellationToken)
    {
        var sync = services.GetRequiredService<IHirehubHandoffSyncService>();
        var dates = services.GetRequiredService<IDateService>();

        var result = await sync.SyncQueued(dates.CurrentDate);
        if (result.Planned > 0 || result.Aborted)
        {
            _logger.LogInformation(
                "HireHub hand-off sync: {Planned} planned, {Created} created, {Updated} updated, {Unchanged} unchanged, {Failed} failed{Aborted}",
                result.Planned, result.Created, result.Updated, result.Unchanged, result.Failed, result.Aborted ? " (stopped early or off)" : string.Empty);
        }
    }
}
