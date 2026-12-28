using Microsoft.Extensions.Logging.Abstractions;
using Nullref.RecruiterCrm.DataStorage.Services.Core.RecurringJobs;
using Nullref.RecruiterCrm.WebsiteApi.HostedServices;

namespace Nullref.RecruiterCrm.WebsiteApi.Tests.HostedServices;

public class RecurringJobWorkerTests
{
    private sealed class CountingJob : IRecurringJob
    {
        private readonly TaskCompletionSource _twice = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _runs;

        public string Name => "Counting";
        public TimeSpan Interval => TimeSpan.FromMilliseconds(5);
        public int Runs => Volatile.Read(ref _runs);
        public Task Twice => _twice.Task;

        public Task Run(CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _runs) >= 2)
                _twice.TrySetResult();
            return Task.CompletedTask;
        }
    }

    private sealed class BrokenJob : IRecurringJob
    {
        public string Name => "Broken";
        public TimeSpan Interval => TimeSpan.FromMilliseconds(5);
        public Task Run(CancellationToken cancellationToken) => throw new InvalidOperationException("boom");
    }

    private static RecurringJobWorker Worker(bool enabled, params IRecurringJob[] jobs)
        => new(jobs, NullLogger<RecurringJobWorker>.Instance, enabled, TimeSpan.Zero);

    [Fact]
    public async Task Worker_RunsAJobOnItsIntervalUntilStopped()
    {
        var job = new CountingJob();
        var worker = Worker(true, job);

        await worker.StartAsync(CancellationToken.None);
        var finished = await Task.WhenAny(job.Twice, Task.Delay(TimeSpan.FromSeconds(10)));
        await worker.StopAsync(CancellationToken.None);

        Assert.Same(job.Twice, finished);
        Assert.True(job.Runs >= 2);
    }

    [Fact]
    public async Task Worker_Stopped_RunsNoMore()
    {
        var job = new CountingJob();
        var worker = Worker(true, job);
        await worker.StartAsync(CancellationToken.None);
        await Task.WhenAny(job.Twice, Task.Delay(TimeSpan.FromSeconds(10)));
        await worker.StopAsync(CancellationToken.None);

        var after = job.Runs;
        await Task.Delay(50);

        Assert.Equal(after, job.Runs);
    }

    [Fact]
    public async Task Worker_Disabled_RunsNothing()
    {
        var job = new CountingJob();
        var worker = Worker(false, job);

        await worker.StartAsync(CancellationToken.None);
        await Task.Delay(50);
        await worker.StopAsync(CancellationToken.None);

        Assert.Equal(0, job.Runs);
    }

    [Fact]
    public async Task Worker_ABrokenJobDoesNotStopTheOthers()
    {
        var good = new CountingJob();
        var worker = Worker(true, new BrokenJob(), good);

        await worker.StartAsync(CancellationToken.None);
        var finished = await Task.WhenAny(good.Twice, Task.Delay(TimeSpan.FromSeconds(10)));
        await worker.StopAsync(CancellationToken.None);

        Assert.Same(good.Twice, finished);
    }
}
