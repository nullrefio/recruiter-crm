using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.SequenceDispatch.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.RecurringJobs;

/// <summary>
/// Runs <see cref="ISequenceDispatchService.DispatchDueSteps"/> every <c>Messaging:DispatchIntervalMinutes</c> (default 5,
/// decision D7). The job is only the timer's target; every rule about who may be messaged lives in the service and the gate.
/// </summary>
[SingletonLifetime]
public class SequenceDispatchJob : RecurringJobBase
{
    private readonly TimeSpan _interval;

    public SequenceDispatchJob(ILoggerFactory loggerFactory, IServiceScopeFactory scopeFactory, MessagingSettings settings)
        : base(loggerFactory, scopeFactory)
    {
        _interval = TimeSpan.FromMinutes(Math.Clamp(settings.ThrowIfArgumentNull().DispatchIntervalMinutes, 1, MessagingSettings.MaxDispatchIntervalMinutes));
    }

    public override string Name => "SequenceDispatch";

    public override TimeSpan Interval => _interval;

    protected override async Task Execute(IServiceProvider services, CancellationToken cancellationToken)
    {
        var dispatcher = services.GetRequiredService<ISequenceDispatchService>();
        await dispatcher.DispatchDueSteps();
    }
}
