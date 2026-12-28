using Microsoft.Extensions.DependencyInjection;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.SequenceDispatch.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.SequenceDispatch.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.RecurringJobs;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.RecurringJobs;

public class SequenceDispatchJobTests
{
    private sealed class CountingDispatcher : ISequenceDispatchService
    {
        public int Calls { get; private set; }

        public Task<DispatchSummary> DispatchDueSteps()
        {
            Calls++;
            return Task.FromResult(new DispatchSummary());
        }
    }

    private static (SequenceDispatchJob Job, CountingDispatcher Dispatcher, ServiceProvider Provider) Build(MessagingSettings? settings = null)
    {
        var dispatcher = new CountingDispatcher();
        var services = new ServiceCollection();
        services.AddScoped<ISequenceDispatchService>(_ => dispatcher);
        var provider = services.BuildServiceProvider();
        var job = new SequenceDispatchJob(NullLoggerFactory.Instance, provider.GetRequiredService<IServiceScopeFactory>(), settings ?? new MessagingSettings());
        return (job, dispatcher, provider);
    }

    [Fact]
    public async Task Run_CallsDispatchDueSteps()
    {
        var (job, dispatcher, provider) = Build();
        using var owner = provider;

        await job.Run(CancellationToken.None);

        Assert.Equal(1, dispatcher.Calls);
    }

    [Fact]
    public void Interval_DefaultsToFiveMinutes_AndFollowsTheSetting()
    {
        var (defaultJob, _, p1) = Build();
        var (custom, _, p2) = Build(new MessagingSettings { DispatchIntervalMinutes = 15 });
        using var a = p1;
        using var b = p2;

        Assert.Equal(TimeSpan.FromMinutes(5), defaultJob.Interval);
        Assert.Equal(TimeSpan.FromMinutes(15), custom.Interval);
        Assert.Equal("SequenceDispatch", defaultJob.Name);
    }

    [Fact]
    public void Interval_IsNeverZeroOrNegative()
    {
        var (job, _, provider) = Build(new MessagingSettings { DispatchIntervalMinutes = 0 });
        using var owner = provider;

        Assert.Equal(TimeSpan.FromMinutes(1), job.Interval);
    }
}
