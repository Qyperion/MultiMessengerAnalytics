using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class WorkflowRetryHelperTests : IDisposable
{
    public WorkflowRetryHelperTests()
    {
        WorkflowRetryHelper.DelayAsync = (delay, token) =>
        {
            Delays.Add(delay);
            return Task.CompletedTask;
        };
    }

    private List<TimeSpan> Delays { get; } = [];

    [Fact]
    public async Task RequiredAsync_WhenActionSucceeds_ReturnsResultAfterOneCall()
    {
        // Arrange
        var calls = 0;

        // Act
        var result = await WorkflowRetryHelper.RequiredAsync(_ =>
        {
            calls++;
            return Task.FromResult("ok");
        }, "success", CancellationToken.None);

        // Assert
        result.Should().Be("ok");
        calls.Should().Be(1);
        Delays.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(TransientExceptions))]
    public void IsTransient_WithTransientException_ReturnsTrue(Exception exception)
    {
        // Arrange / Act
        var result = WorkflowRetryHelper.IsTransient(exception);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public async Task RequiredAsync_WhenOperationIsCanceled_ThrowsWithoutRetry()
    {
        // Arrange
        var calls = 0;

        // Act
        var act = () => WorkflowRetryHelper.RequiredAsync<string>(_ =>
        {
            calls++;
            throw new OperationCanceledException();
        }, "cancel", CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        calls.Should().Be(1);
        Delays.Should().BeEmpty();
    }

    [Fact]
    public async Task RequiredAsync_WhenExceptionIsPermanent_ThrowsWithoutRetry()
    {
        // Arrange
        var calls = 0;
        var exception = new InvalidOperationException("permanent");

        // Act
        var act = () => WorkflowRetryHelper.RequiredAsync<string>(_ =>
        {
            calls++;
            throw exception;
        }, "permanent", CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().Where(ex => ReferenceEquals(ex, exception));
        calls.Should().Be(1);
    }

    [Fact]
    public async Task RequiredAsync_WhenMaxAttemptsIsOne_DoesNotRetryTransientFailure()
    {
        // Arrange
        var calls = 0;

        // Act
        var act = () => WorkflowRetryHelper.RequiredAsync<string>(_ =>
        {
            calls++;
            throw new TimeoutException("temporary");
        }, "max-one", CancellationToken.None, maxAttempts: 1);

        // Assert
        await act.Should().ThrowAsync<TimeoutException>();
        calls.Should().Be(1);
        Delays.Should().BeEmpty();
    }

    [Fact]
    public async Task RequiredAsync_WhenTransientFailuresEventuallyStop_ReturnsResult()
    {
        // Arrange
        var calls = 0;

        // Act
        var result = await WorkflowRetryHelper.RequiredAsync(_ =>
        {
            calls++;
            if (calls < 3)
                throw new IOException("temporary");

            return Task.FromResult(42);
        }, "eventual-success", CancellationToken.None, maxAttempts: 4);

        // Assert
        result.Should().Be(42);
        calls.Should().Be(3);
        Delays.Should().Equal(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2));
    }

    [Theory]
    [MemberData(nameof(FailuresOnlyTheirProviderCanRead))]
    public void IsTransient_WhenOnlyAProvidersOwnErrorSaysSo_ReturnsFalse(Exception exception)
    {
        // Arrange / Act
        var result = WorkflowRetryHelper.IsTransient(exception);

        // Assert
        result.Should().BeFalse("a provider tells a failure worth another try by the shared exceptions");
    }

    [Fact]
    public async Task RequiredAsync_WhenThrottledWithoutAStatedWait_BacksOffLikeAnyTransientFailure()
    {
        // Arrange
        var calls = 0;

        // Act
        var result = await WorkflowRetryHelper.RequiredAsync(_ =>
        {
            calls++;
            if (calls < 3)
                throw new ProviderThrottledException(Messenger, retryAfter: null, new Exception("slow down"));

            return Task.FromResult("ok");
        }, "throttled-unknown-wait", CancellationToken.None);

        // Assert
        result.Should().Be("ok");
        Delays.Should().Equal(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task RequiredAsync_WhenFloodWaitBelowOneMinute_HonorsExactServerWait()
    {
        // Arrange
        var calls = 0;

        // Act
        var result = await WorkflowRetryHelper.RequiredAsync(_ =>
        {
            calls++;
            if (calls == 1)
                throw Throttled(seconds: 30);

            return Task.FromResult("ok");
        }, "flood-below-minute", CancellationToken.None);

        // Assert
        result.Should().Be("ok");
        Delays.Should().Equal(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task RequiredAsync_WhenFloodWaitAboveOneMinuteBelowThreshold_HonorsExactServerWaitUncapped()
    {
        // Arrange — 180s exceeds the 60s backoff cap but stays under the 5-minute fail-fast ceiling, so it must be
        // honoured exactly rather than clamped to 60s, which would retry while the server still throttles.
        var calls = 0;

        // Act
        var result = await WorkflowRetryHelper.RequiredAsync(_ =>
        {
            calls++;
            if (calls == 1)
                throw Throttled(seconds: 180);

            return Task.FromResult("ok");
        }, "flood-above-minute", CancellationToken.None);

        // Assert
        result.Should().Be("ok");
        Delays.Should().Equal(TimeSpan.FromSeconds(180));
    }

    [Fact]
    public async Task RequiredAsync_WhenFloodWaitAboveThreshold_FailsFastWithUserFacingMessage()
    {
        // Arrange — 600s (10 min) is above the 5-minute ceiling.
        var calls = 0;

        // Act
        var act = () => WorkflowRetryHelper.RequiredAsync<string>(_ =>
        {
            calls++;
            throw Throttled(seconds: 600);
        }, "flood-above-threshold", CancellationToken.None);

        // Assert
        var thrown = await act.Should().ThrowAsync<ThrottleWaitTooLongException>();
        thrown.Which.Message.Should().Be("Telegram asked to wait 10 min before continuing — please try again later.");
        calls.Should().Be(1, "a flood above the ceiling must not be retried");
        Delays.Should().BeEmpty();
    }

    [Fact]
    public async Task RequiredAsync_WhenEveryTryIsThrottled_FailsWithASentenceThatNamesTheMessenger()
    {
        // Arrange
        var calls = 0;

        // Act
        var act = () => WorkflowRetryHelper.RequiredAsync<string>(_ =>
        {
            calls++;
            throw Throttled(seconds: 30);
        }, "always-throttled", CancellationToken.None, maxAttempts: 3);

        // Assert
        var thrown = await act.Should().ThrowAsync<RetriesExhaustedException>();
        thrown.Which.GetBaseException().Message.Should().Be(
            "Telegram keeps asking to slow down — please try again later.",
            "a failed chat's reason is the innermost exception's message");
        calls.Should().Be(3);
        Delays.Should().Equal(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task RequiredAsync_WhenEveryTryBreaksTheConnection_FailsWithASentence()
    {
        // Act
        var act = () => WorkflowRetryHelper.RequiredAsync<string>(
            _ => throw new TransientProviderException(new Exception("connection shut down")),
            "always-broken", CancellationToken.None, maxAttempts: 3);

        // Assert
        var thrown = await act.Should().ThrowAsync<RetriesExhaustedException>();
        thrown.Which.GetBaseException().Message.Should().Be("The connection kept breaking — please try again later.");
    }

    [Fact]
    public async Task RequiredAsync_WhenEveryTryFailsInWordsOfItsOwn_FailsWithThoseWords()
    {
        // Arrange
        var lostPage = new IOException("The chat has lost a page.");

        // Act
        var act = () => WorkflowRetryHelper.RequiredAsync<string>(
            _ => throw lostPage, "always-lost", CancellationToken.None, maxAttempts: 3);

        // Assert
        await act.Should().ThrowAsync<IOException>().Where(
            thrown => ReferenceEquals(thrown, lostPage), "what an import says of its own file tells more than a sentence about the connection");
    }

    [Fact]
    public async Task RequiredAsync_WhenCanceledDuringFloodWait_UnwindsPromptly()
    {
        // Arrange — the delay seam honours the token and cancels mid-wait, mimicking a circuit teardown while the
        // step is parked on a long flood-wait. The wait must abort at once rather than run to completion.
        using var cts = new CancellationTokenSource();
        WorkflowRetryHelper.DelayAsync = async (delay, token) =>
        {
            await cts.CancelAsync();
            await Task.Delay(delay, token);
        };

        // Act
        var act = () => WorkflowRetryHelper.RequiredAsync<string>(
            _ => throw Throttled(seconds: 30),
            "flood-canceled", cts.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task RequiredAsync_WhenThrottledWhileALoadIsShown_TellsThePauseWithItsMessengerAndEnd_AndEndsItBeforeTheNextTry()
    {
        // Arrange
        var waits = new RecordedWaits();
        var calls = 0;
        var before = DateTimeOffset.UtcNow;

        // Act
        string result;
        using (WorkflowRetryHelper.ShowWaitsTo(waits))
        {
            result = await WorkflowRetryHelper.RequiredAsync(_ =>
            {
                waits.Events.Add("call");
                return ++calls == 1 ? throw Throttled(seconds: 30) : Task.FromResult("ok");
            }, "throttled-once", CancellationToken.None);
        }

        var after = DateTimeOffset.UtcNow;

        // Assert
        result.Should().Be("ok");
        waits.Events.Should().Equal("call", "begin", "end", "call");
        var wait = waits.Waits.Should().ContainSingle().Subject;
        wait.MessengerName.Should().Be(Messenger);
        wait.Until.Should().BeOnOrAfter(before + TimeSpan.FromSeconds(30)).And.BeOnOrBefore(after + TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task RequiredAsync_WhenCanceledDuringAShownPause_EndsThePause()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        WorkflowRetryHelper.DelayAsync = async (delay, token) =>
        {
            await cts.CancelAsync();
            await Task.Delay(delay, token);
        };
        var waits = new RecordedWaits();

        // Act
        var act = async () =>
        {
            using (WorkflowRetryHelper.ShowWaitsTo(waits))
                await WorkflowRetryHelper.RequiredAsync<string>(_ => throw Throttled(seconds: 30), "flood-canceled", cts.Token);
        };

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        waits.Events.Should().Equal("begin", "end");
    }

    [Fact]
    public async Task RequiredAsync_WhenAPassingFailureIsNoDemandToWait_TellsNoPause()
    {
        // Arrange
        var waits = new RecordedWaits();
        var calls = 0;

        // Act
        using (WorkflowRetryHelper.ShowWaitsTo(waits))
        {
            await WorkflowRetryHelper.RequiredAsync(
                _ => ++calls == 1 ? throw new IOException("io") : Task.FromResult("ok"), "io-once", CancellationToken.None);
        }

        // Assert
        waits.Events.Should().BeEmpty();
        Delays.Should().ContainSingle();
    }

    [Fact]
    public async Task RequiredAsync_AfterTheShowingEnds_TellsNoPause()
    {
        // Arrange
        var waits = new RecordedWaits();
        var calls = 0;
        WorkflowRetryHelper.ShowWaitsTo(waits).Dispose();

        // Act
        await WorkflowRetryHelper.RequiredAsync(
            _ => ++calls == 1 ? throw Throttled(seconds: 30) : Task.FromResult("ok"), "throttled-once", CancellationToken.None);

        // Assert
        waits.Events.Should().BeEmpty();
        Delays.Should().Equal(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task OptionalAsync_WhenEveryTryIsThrottled_AnswersNothingAfterTheRetries()
    {
        // Arrange
        var calls = 0;

        // Act
        var result = await WorkflowRetryHelper.OptionalAsync<string>(_ =>
        {
            calls++;
            throw Throttled(seconds: 30);
        }, "always-throttled", "going on without it", CancellationToken.None, maxAttempts: 3);

        // Assert
        result.Should().BeNull();
        calls.Should().Be(3);
    }

    [Fact]
    public async Task OptionalAsync_WhenTheCallFailsForGood_AnswersNothingWithoutRetry()
    {
        // Arrange
        var calls = 0;

        // Act
        var result = await WorkflowRetryHelper.OptionalAsync<string>(_ =>
        {
            calls++;
            throw new InvalidOperationException("CHANNEL_PRIVATE");
        }, "permanent", "going on without it", CancellationToken.None);

        // Assert
        result.Should().BeNull();
        calls.Should().Be(1);
        Delays.Should().BeEmpty();
    }

    [Fact]
    public async Task OptionalAsync_WhenAskedToWaitTooLong_AnswersNothing()
    {
        // Act
        var result = await WorkflowRetryHelper.OptionalAsync<string>(
            _ => throw Throttled(seconds: 600), "long-wait", "going on without it", CancellationToken.None);

        // Assert
        result.Should().BeNull();
        Delays.Should().BeEmpty();
    }

    [Fact]
    public async Task OptionalAsync_WhenTheStepIsCanceled_Throws()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act
        var act = () => WorkflowRetryHelper.OptionalAsync<string>(
            _ => Task.FromResult("ok"), "canceled", "going on without it", cts.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task OptionalAsync_NonGenericOverload_TellsWhetherTheCallWentThrough()
    {
        // Act
        var done = await WorkflowRetryHelper.OptionalAsync(
            _ => Task.CompletedTask, "done", "going on without it", CancellationToken.None);
        var failed = await WorkflowRetryHelper.OptionalAsync(
            _ => throw new InvalidOperationException("LOCATION_INVALID"), "failed", "going on without it", CancellationToken.None);

        // Assert
        done.Should().BeTrue();
        failed.Should().BeFalse();
    }

    [Fact]
    public async Task RequiredAsync_WhenTheMessengerEndedTheSession_FailsAtOnceWithIt()
    {
        // Arrange
        var calls = 0;
        var ended = new ProviderSessionEndedException(Messenger, new Exception("AUTH_KEY_UNREGISTERED"));

        // Act
        var act = () => WorkflowRetryHelper.RequiredAsync<string>(_ =>
        {
            calls++;
            throw ended;
        }, "ended", CancellationToken.None);

        // Assert
        (await act.Should().ThrowAsync<ProviderSessionEndedException>()).Which.Should().BeSameAs(ended);
        calls.Should().Be(1);
        Delays.Should().BeEmpty();
    }

    [Fact]
    public async Task OptionalAsync_WhenTheMessengerEndedTheSession_GoesOnWithoutAskingAgain()
    {
        // Arrange
        var calls = 0;

        // Act
        var result = await WorkflowRetryHelper.OptionalAsync<string>(_ =>
        {
            calls++;
            throw new ProviderSessionEndedException(Messenger, new Exception("AUTH_KEY_UNREGISTERED"));
        }, "ended", "going on without it", CancellationToken.None);

        // Assert
        result.Should().BeNull();
        calls.Should().Be(1);
        Delays.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OptionalAsync_InARound_AfterAFailureThatLasts_AnswersWithNothingWithoutAsking(bool sessionEnded)
    {
        // Arrange
        var round = new OptionalCallRound();
        var laterCalls = 0;

        // Act
        await WorkflowRetryHelper.OptionalAsync(
            Task<string> (_) => throw WorkflowTestFactory.LastingFailure(sessionEnded), "first", "nothing", CancellationToken.None, round: round);
        var later = await WorkflowRetryHelper.OptionalAsync(
            _ =>
            {
                laterCalls++;
                return Task.FromResult("answer");
            }, "later", "nothing", CancellationToken.None, round: round);

        // Assert
        round.HasEnded.Should().BeTrue();
        later.Should().BeNull();
        laterCalls.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(FailuresOfOneCall))]
    public async Task OptionalAsync_InARound_AfterAFailureOfOneCall_AsksOn(Exception failure)
    {
        // Arrange
        var round = new OptionalCallRound();

        // Act
        await WorkflowRetryHelper.OptionalAsync(
            Task<string> (_) => throw failure, "first", "nothing", CancellationToken.None, round: round);
        var later = await WorkflowRetryHelper.OptionalAsync(
            _ => Task.FromResult("answer"), "later", "nothing", CancellationToken.None, round: round);

        // Assert
        round.HasEnded.Should().BeFalse();
        later.Should().Be("answer");
    }

    [Theory]
    [MemberData(nameof(TransientExceptions))]
    public async Task OptionalAsync_InARoundThatEndsWhenTriesRunOut_AfterThem_AsksNoMore(Exception failure)
    {
        // Arrange
        var round = new OptionalCallRound(endsWhenTriesRunOut: true);
        var calls = 0;

        // Act
        for (var call = 0; call < 2; call++)
        {
            await WorkflowRetryHelper.OptionalAsync<string>(_ =>
            {
                calls++;
                throw failure;
            }, "lost", "nothing", CancellationToken.None, maxAttempts: 3, round: round);
        }

        // Assert
        round.HasEnded.Should().BeTrue();
        calls.Should().Be(3);
    }

    [Theory]
    [MemberData(nameof(TransientExceptions))]
    public async Task RequiredAsync_WhenTheUserStopsTheLoadInAPause_EndsThePauseAtOnce(Exception failure)
    {
        // Arrange
        using var stop = new CancellationTokenSource();
        var waits = new RecordedWaits { StopToken = stop.Token };
        var calls = 0;
        WorkflowRetryHelper.DelayAsync = async (_, token) =>
        {
            await stop.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        };

        // Act
        using var shown = WorkflowRetryHelper.ShowWaitsTo(waits);
        var act = () => WorkflowRetryHelper.RequiredAsync<string>(_ =>
        {
            calls++;
            throw failure;
        }, "stopped", CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<LoadStoppedException>();
        calls.Should().Be(1);
        waits.Events.Should().Equal(failure is ProviderThrottledException ? ["begin", "end"] : []);
    }

    [Fact]
    public async Task RequiredAsync_WhenTheUserStopsTheLoadWhileTheCallItselfWaits_EndsTheCall()
    {
        // Arrange
        using var stop = new CancellationTokenSource();

        // Act
        using var shown = WorkflowRetryHelper.ShowWaitsTo(new RecordedWaits { StopToken = stop.Token });
        var act = () => WorkflowRetryHelper.RequiredAsync(async token =>
        {
            await stop.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return "ok";
        }, "stopped-in-the-call", CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<LoadStoppedException>();
    }

    [Fact]
    public async Task OptionalAsync_WhenTheUserStopsTheLoadInAPause_AnswersNothing_AndEndsTheRound()
    {
        // Arrange
        using var stop = new CancellationTokenSource();
        var round = new OptionalCallRound();
        WorkflowRetryHelper.DelayAsync = async (_, token) =>
        {
            await stop.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        };

        // Act
        using var shown = WorkflowRetryHelper.ShowWaitsTo(new RecordedWaits { StopToken = stop.Token });
        var result = await WorkflowRetryHelper.OptionalAsync<string>(
            _ => throw Throttled(seconds: 30), "stopped", "going on without it", CancellationToken.None, round: round);

        // Assert
        result.Should().BeNull();
        round.HasEnded.Should().BeTrue();
    }

    [Fact]
    public async Task RequiredAsync_WhenTheHostStopsTheStepInAPause_ThrowsTheCancellation()
    {
        // Arrange
        using var step = new CancellationTokenSource();
        WorkflowRetryHelper.DelayAsync = async (_, token) =>
        {
            await step.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        };

        // Act
        using var shown = WorkflowRetryHelper.ShowWaitsTo(new RecordedWaits());
        var act = () => WorkflowRetryHelper.RequiredAsync<string>(_ => throw Throttled(seconds: 30), "host-stops", step.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    public void Dispose() => WorkflowRetryHelper.DelayAsync = NoRetryDelay.Skip;

    private const string Messenger = "Telegram";

    private static ProviderThrottledException Throttled(int seconds) =>
        new(Messenger, TimeSpan.FromSeconds(seconds), new Exception("slow down"));

    public static TheoryData<Exception> TransientExceptions() =>
    [
        new IOException("io"),
        new TimeoutException("timeout"),
        new TransientProviderException(new Exception("connection shut down")),
        Throttled(seconds: 30),
        new ProviderThrottledException(Messenger, retryAfter: null, new Exception("slow down")),
    ];

    public static TheoryData<Exception> FailuresOfOneCall() =>
    [
        new InvalidOperationException("MSG_ID_INVALID"),
        new IOException("io"),
        Throttled(seconds: 30),
    ];

    public static TheoryData<Exception> FailuresOnlyTheirProviderCanRead() =>
    [
        new Exception("RPC error FLOOD_WAIT_30"),
        new WTException("connection shut down"),
    ];

    private sealed class RecordedWaits : IShowsProviderWaits
    {
        public List<string> Events { get; } = [];

        public List<ProviderWait> Waits { get; } = [];

        public CancellationToken StopToken { get; init; }

        public void BeginProviderWait(ProviderWait wait)
        {
            Waits.Add(wait);
            Events.Add("begin");
        }

        public void EndProviderWait() => Events.Add("end");
    }

    /// <summary>Stands for a client library's own exception, which only its type name could give away.</summary>
    private sealed class WTException(string message) : Exception(message);
}
