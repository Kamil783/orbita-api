using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orbita.Application.Abstractions.Jobs;
using Orbita.Infrastructure.Jobs;

namespace Orbita.UnitTests;

public class DailyTaskRunnerTests
{
    [Fact]
    public async Task Runner_ExecutesAllJobsAndDisposesScopesAsynchronously()
    {
        var state = new State();
        var services = new ServiceCollection();
        services.AddScoped(_ => new AsyncResource(state));
        services.AddScoped<IDailyJob>(sp => new ProbeJob(sp.GetRequiredService<AsyncResource>(), state));
        services.AddScoped<IDailyJob>(sp => new ProbeJob(sp.GetRequiredService<AsyncResource>(), state));
        await using var provider = services.BuildServiceProvider();
        var logger = new CaptureLogger();
        using var runner = new DailyTaskRunnerService(provider.GetRequiredService<IServiceScopeFactory>(), logger);

        await runner.StartAsync(CancellationToken.None);
        await runner.StopAsync(CancellationToken.None);

        state.Executions.Should().Be(2);
        state.Disposals.Should().Be(3); // discovery + отдельный scope для каждой job
        logger.Errors.Should().BeEmpty();
    }

    private sealed class State
    {
        public int Executions;
        public int Disposals;
    }

    private sealed class AsyncResource(State state) : IAsyncDisposable
    {
        public bool Disposed { get; private set; }
        public ValueTask DisposeAsync()
        {
            Disposed = true;
            state.Disposals++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ProbeJob(AsyncResource resource, State state) : IDailyJob
    {
        public string Name => "ReminderScopeProbe";
        public Task ExecuteAsync(CancellationToken ct)
        {
            resource.Disposed.Should().BeFalse();
            state.Executions++;
            return Task.CompletedTask;
        }
    }

    private sealed class CaptureLogger : ILogger<DailyTaskRunnerService>
    {
        public List<Exception> Errors { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error,
            Func<TState, Exception?, string> formatter)
        {
            if (error is not null) Errors.Add(error);
        }
    }
}
