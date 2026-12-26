using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Middlewares;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using WorkflowCore.Interface;
using WorkflowCore.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Middlewares;

public class WorkflowStepCachingMiddlewareTests
{
    [Fact]
    public async Task HandleAsync_WhenWorkflowDataCarriesNoAppState_CallsNext()
    {
        // Arrange
        var middleware = new WorkflowStepCachingMiddleware();
        var context = new FakeStepExecutionContext { Workflow = new WorkflowInstance { Data = new object() } };
        var nextCalls = 0;

        // Act
        await middleware.HandleAsync(context, new FakeCacheableStepBody(), Next);

        // Assert
        nextCalls.Should().Be(1);
        return;

        Task<ExecutionResult> Next()
        {
            nextCalls++;
            return Task.FromResult(ExecutionResult.Next());
        }
    }

    [Fact]
    public async Task HandleAsync_WhenBodyIsNotCacheable_CallsNext()
    {
        // Arrange
        var middleware = new WorkflowStepCachingMiddleware();
        var context = new FakeStepExecutionContext(new ScopedAppState { Services = { CacheService = new FakeCacheService() } });
        var nextCalls = 0;

        // Act
        await middleware.HandleAsync(context, new InlineStepBody(), () =>
        {
            nextCalls++;
            return Task.FromResult(ExecutionResult.Next());
        });

        // Assert
        nextCalls.Should().Be(1);
    }

    [Fact]
    public async Task HandleAsync_WhenStepDeclinesCaching_CallsNextWithoutCacheLookup()
    {
        // Arrange
        var cache = new FakeCacheService();
        var body = new FakeCacheableStepBody { ShouldCache = false };
        var middleware = new WorkflowStepCachingMiddleware();
        var context = new FakeStepExecutionContext(new ScopedAppState { Services = { CacheService = cache } });

        // Act
        await middleware.HandleAsync(context, body, () => Task.FromResult(ExecutionResult.Next()));

        // Assert
        cache.TryGetCalls.Should().Be(0);
        cache.SaveCalls.Should().Be(0);
    }

    [Fact]
    public async Task HandleAsync_WhenCacheHitHasResult_SetsStepResultAndSkipsNext()
    {
        // Arrange
        var cache = new FakeCacheService();
        cache.Seed("step", "store", "cached");
        var body = new FakeCacheableStepBody();
        var middleware = new WorkflowStepCachingMiddleware();
        var context = new FakeStepExecutionContext(new ScopedAppState { Services = { CacheService = cache } });
        var nextCalls = 0;

        // Act
        var result = await middleware.HandleAsync(context, body, () =>
        {
            nextCalls++;
            return Task.FromResult(ExecutionResult.Next());
        });

        // Assert
        result.Should().NotBeNull();
        body.StepResult.Should().Be("cached");
        nextCalls.Should().Be(0);
    }

    public static TheoryData<string> DataKinds => [nameof(ScopedAppState), nameof(DialogLoadingRun), nameof(GlobalLoadingRun)];

    [Theory]
    [MemberData(nameof(DataKinds))]
    public async Task HandleAsync_ReadsTheCacheOfTheAppStateEveryWorkflowDataCarries(string dataKind)
    {
        // Arrange
        var cache = new FakeCacheService();
        cache.Seed("step", "store", "cached");
        var appState = new ScopedAppState { Services = { CacheService = cache } };
        object data = dataKind switch
        {
            nameof(DialogLoadingRun) => new DialogLoadingRun { AppState = appState },
            nameof(GlobalLoadingRun) => new GlobalLoadingRun { AppState = appState },
            _ => appState,
        };
        var body = new FakeCacheableStepBody();
        var context = new FakeStepExecutionContext { Workflow = new WorkflowInstance { Data = data } };

        // Act
        await new WorkflowStepCachingMiddleware().HandleAsync(context, body, () => Task.FromResult(ExecutionResult.Next()));

        // Assert
        body.StepResult.Should().Be("cached");
    }

    [Fact]
    public async Task HandleAsync_WhenCacheHitContainsNull_TreatsItAsMiss()
    {
        // Arrange
        var cache = new FakeCacheService();
        cache.Seed("step", "store", null!);
        var body = new FakeCacheableStepBody { StepResult = "fresh" };
        var middleware = new WorkflowStepCachingMiddleware();
        var context = new FakeStepExecutionContext(new ScopedAppState { Services = { CacheService = cache } });
        var nextCalls = 0;

        // Act
        await middleware.HandleAsync(context, body, () =>
        {
            nextCalls++;
            return Task.FromResult(ExecutionResult.Next());
        });

        // Assert
        nextCalls.Should().Be(1);
        cache.SaveCalls.Should().Be(1);
    }

    [Fact]
    public async Task HandleAsync_WhenCacheMissAndStepProducesResult_SavesResult()
    {
        // Arrange
        var cache = new FakeCacheService();
        var body = new FakeCacheableStepBody();
        var middleware = new WorkflowStepCachingMiddleware();
        var context = new FakeStepExecutionContext(new ScopedAppState { Services = { CacheService = cache } });
        var nextCalls = 0;

        // Act
        await middleware.HandleAsync(context, body, () =>
        {
            nextCalls++;
            body.StepResult = "fresh";
            return Task.FromResult(ExecutionResult.Next());
        });

        // Assert
        nextCalls.Should().Be(1);
        cache.SavedEntries.Should().ContainSingle(x => x.Id == "step" && x.Store == "store" && (string)x.Entry == "fresh");
    }

    [Fact]
    public async Task HandleAsync_WhenCacheMissAndStepResultIsNull_DoesNotSave()
    {
        // Arrange
        var cache = new FakeCacheService();
        var body = new FakeCacheableStepBody { StepResult = null };
        var middleware = new WorkflowStepCachingMiddleware();
        var context = new FakeStepExecutionContext(new ScopedAppState { Services = { CacheService = cache } });

        // Act
        await middleware.HandleAsync(context, body, () => Task.FromResult(ExecutionResult.Next()));

        // Assert
        cache.SaveCalls.Should().Be(0);
    }

    private sealed class FakeCacheableStepBody : StepBody, ICacheableStepBody
    {
        public bool ShouldCache { get; init; } = true;
        public object? StepResult { get; set; }
        public override ExecutionResult Run(IStepExecutionContext context) => ExecutionResult.Next();
        public bool ShouldBeCached() => ShouldCache;
        public string GetStoreName() => "store";
        public string GetStepName() => "step";
        public object GetStepResult() => StepResult!;
        public void SetStepResult(object result) => StepResult = result;
    }

    private sealed class InlineStepBody : StepBody
    {
        public override ExecutionResult Run(IStepExecutionContext context) => ExecutionResult.Next();
    }
}
