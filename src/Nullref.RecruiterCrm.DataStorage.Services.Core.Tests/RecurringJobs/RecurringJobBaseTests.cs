using Microsoft.Extensions.DependencyInjection;
using Nullref.RecruiterCrm.DataStorage.Services.Core.RecurringJobs;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.RecurringJobs;

public class RecurringJobBaseTests
{
    private sealed class TestJob : RecurringJobBase
    {
        private readonly Func<IServiceProvider, CancellationToken, Task> _work;

        public TestJob(IServiceScopeFactory scopeFactory, Func<IServiceProvider, CancellationToken, Task> work)
            : base(NullLoggerFactory.Instance, scopeFactory)
        {
            _work = work;
        }

        public override string Name => "Test";

        public override TimeSpan Interval => TimeSpan.FromMinutes(5);

        protected override Task Execute(IServiceProvider services, CancellationToken cancellationToken) => _work(services, cancellationToken);
    }

    private sealed class ScopedMarker
    {
    }

    private static (ServiceProvider Provider, IServiceScopeFactory Factory) Build()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedMarker>();
        var provider = services.BuildServiceProvider();
        return (provider, provider.GetRequiredService<IServiceScopeFactory>());
    }

    [Fact]
    public async Task Run_GivesEachRunItsOwnScope()
    {
        // Arrange
        var (provider, factory) = Build();
        using var owner = provider;
        var seen = new List<ScopedMarker>();
        var job = new TestJob(factory, (sp, _) =>
        {
            seen.Add(sp.GetRequiredService<ScopedMarker>());
            return Task.CompletedTask;
        });

        // Act
        await job.Run(CancellationToken.None);
        await job.Run(CancellationToken.None);

        // Assert
        Assert.Equal(2, seen.Count);
        Assert.NotSame(seen[0], seen[1]);
    }

    [Fact]
    public async Task Run_AnExceptionInTheWork_NeverEscapes_AndTheNextRunStillHappens()
    {
        // Arrange
        var (provider, factory) = Build();
        using var owner = provider;
        var runs = 0;
        var job = new TestJob(factory, (_, _) =>
        {
            runs++;
            throw new InvalidOperationException("boom");
        });

        // Act
        await job.Run(CancellationToken.None);
        await job.Run(CancellationToken.None);

        // Assert
        Assert.Equal(2, runs);
    }

    [Fact]
    public async Task Run_WhileThePreviousRunIsStillGoing_IsSkipped()
    {
        // Arrange
        var (provider, factory) = Build();
        using var owner = provider;
        var release = new TaskCompletionSource();
        var started = new TaskCompletionSource();
        var runs = 0;
        var job = new TestJob(factory, async (_, _) =>
        {
            Interlocked.Increment(ref runs);
            started.TrySetResult();
            await release.Task;
        });

        // Act
        var first = job.Run(CancellationToken.None);
        await started.Task;
        await job.Run(CancellationToken.None);
        release.SetResult();
        await first;

        // Assert
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task Run_Cancelled_IsNotAnError()
    {
        // Arrange
        var (provider, factory) = Build();
        using var owner = provider;
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var job = new TestJob(factory, (_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        });

        // Act and Assert: completes without throwing
        await job.Run(cts.Token);
    }
}
