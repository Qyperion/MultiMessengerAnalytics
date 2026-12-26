using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Auth;

public class ChooseExportOwnerComponentTests
{
    private static readonly FileImportOwnerAuthProvider Question = new(
    [
        new FileImportAuthor("1001", "Olive Owner", 125, 3),
        new FileImportAuthor("2002", "Pat Partner", 1, 1),
    ]);

    [Fact]
    public void EachAuthor_SaysHowMuchTheyWrote_AndInHowManyGroupsWhenMoreThanOne()
    {
        // Act & Assert
        TestStep.CountFor(Question.Authors[0]).Should().Be("125 messages in 3 groups");
        TestStep.CountFor(Question.Authors[1]).Should().Be("1 message");
    }

    [Fact]
    public async Task Continue_BeforeAnyChoice_GoesNowhere()
    {
        // Arrange
        var step = new TestStep(Question);

        // Act
        await step.Go();

        // Assert
        step.Passed.Should().BeEmpty();
    }

    [Fact]
    public async Task Continue_PassesTheChosenAuthorBack_AsTheOwner()
    {
        // Arrange
        var step = new TestStep(Question);

        // Act
        step.Pick(Question.Authors[1]);
        await step.Go();

        // Assert
        step.Passed.Should().ContainSingle().Which.Should().BeOfType<FileImportOwnerAuthProvider>()
            .Which.OwnerUserId.Should().Be("2002");
    }

    [Fact]
    public async Task Continue_AsNoneOfThem_PassesNoOwnerBack()
    {
        // Arrange
        var step = new TestStep(Question);

        // Act
        step.Pick(Question.Authors[0]);
        step.PickNone();
        await step.Go();

        // Assert
        step.Passed.Should().ContainSingle().Which.Should().BeOfType<FileImportOwnerAuthProvider>()
            .Which.Should().BeEquivalentTo(new { OwnerUserId = (string?)null, Question.Authors });
    }

    private sealed class TestStep : ChooseExportOwnerComponent
    {
        private readonly SignInPage _page = new();

        public TestStep(FileImportOwnerAuthProvider question)
        {
            Step = question;
            JsInvoker = new RecordingJsInvoker();
            Proceed = EventCallback.Factory.Create<IAuthProvider>(_page, _page.Passed.Add);
        }

        public List<IAuthProvider> Passed => _page.Passed;

        public static string CountFor(FileImportAuthor author) => CountOf(author);

        public void Pick(FileImportAuthor author) => Choose(author);

        public void PickNone() => ChooseNone();

        public Task Go() => Continue();
    }

    // Stands in for the sign-in page: a callback whose target is the step itself would re-render it, and nothing
    // renders here.
    private sealed class SignInPage
    {
        public List<IAuthProvider> Passed { get; } = [];
    }
}
