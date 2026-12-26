using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components;

public class SignInStepComponentTests
{
    [Fact]
    public async Task ASecondPress_WhileTheStepIsHandedOn_PassesNothing()
    {
        // Arrange
        var step = new TestStep();
        var first = step.Go(new PhoneAuthProvider("+1"));

        // Act
        await step.Go(new PhoneAuthProvider("+2"));
        step.Finish();
        await first;

        // Assert
        step.Passed.Should().ContainSingle().Which.Should().Be(new PhoneAuthProvider("+1"));
        step.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task OnceTheStepIsHandedOn_ItCanBeHandedOnAgain()
    {
        // Arrange
        var step = new TestStep();
        var first = step.Go(new PhoneAuthProvider("+1"));
        step.Finish();
        await first;

        // Act
        var second = step.Go(new PhoneAuthProvider("+2"));
        step.Finish();
        await second;

        // Assert
        step.Passed.Should().Equal(new PhoneAuthProvider("+1"), new PhoneAuthProvider("+2"));
    }

    [Fact]
    public async Task AStepThePageFailsOn_IsNotLeftBusy()
    {
        // Arrange
        var step = new TestStep();
        var go = step.Go(new PhoneAuthProvider("+1"));

        // Act
        step.Fail();
        var failing = async () => await go;

        // Assert
        await failing.Should().ThrowAsync<InvalidOperationException>();
        step.IsBusy.Should().BeFalse();
    }

    private sealed class TestStep : SignInStepComponent
    {
        private readonly SignInPage _page = new();

        public TestStep() => Proceed = EventCallback.Factory.Create<IAuthProvider>(_page, _page.Take);

        public List<IAuthProvider> Passed => _page.Passed;

        public bool IsBusy => IsProceeding;

        public Task Go(IAuthProvider provider) => ProceedWith(provider);

        public void Finish() => _page.Pending.SetResult();

        public void Fail() => _page.Pending.SetException(new InvalidOperationException("The page failed."));
    }

    // Stands in for the sign-in page: a callback whose target is the step itself would re-render it, and nothing
    // renders here.
    private sealed class SignInPage
    {
        public List<IAuthProvider> Passed { get; } = [];

        public TaskCompletionSource Pending { get; private set; } = new();

        public Task Take(IAuthProvider provider)
        {
            Passed.Add(provider);
            Pending = new TaskCompletionSource();
            return Pending.Task;
        }
    }
}
