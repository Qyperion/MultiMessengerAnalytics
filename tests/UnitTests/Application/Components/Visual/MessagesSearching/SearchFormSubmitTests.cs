using AntDesign;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual.MessagesSearching;

public class SearchFormSubmitTests
{
    private static readonly DateTime?[] Typed = [new DateTime(2023, 1, 17), new DateTime(2023, 4, 15)];

    [Fact]
    public async Task ARangeThePickerTakesAfterTheFormWasSubmitted_IsTheOneSearched()
    {
        // Arrange — Enter in the date field submits the form before the picker puts the typed range into the options.
        var options = new TextSearchOptions();
        var form = new StepProbe(options);

        // Act
        var submitted = form.Submit(new EditContext(options));
        options.DateRange = Typed;
        await submitted;

        // Assert
        form.Searched.Should().ContainSingle().Which.Should().BeSameAs(Typed);
    }

    [Fact]
    public async Task AFormThatFailedItsCheckBeforeThePickerTookTheDate_SearchesOnceTheRangeIsWhole()
    {
        // Arrange — the end date is there and the start date is typed: the form checks the half range it still holds.
        var options = new TextSearchOptions { DateRange = [null, new DateTime(2023, 4, 15)] };
        var context = CheckedContext(options);
        (await context.ValidateAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
        var form = new StepProbe(options);

        // Act
        var submitted = form.Submit(context);
        options.DateRange = Typed;
        await submitted;

        // Assert
        form.Searched.Should().ContainSingle().Which.Should().BeSameAs(Typed);
        context.GetValidationMessages().Should().BeEmpty();
    }

    [Fact]
    public async Task AHalfRangeLeftAfterThePause_IsNotSearched()
    {
        // Arrange
        var options = new TextSearchOptions { DateRange = [null, new DateTime(2023, 4, 15)] };
        var context = CheckedContext(options);
        var form = new StepProbe(options);

        // Act
        await form.Submit(context);

        // Assert
        form.Searched.Should().BeEmpty();
        context.GetValidationMessages().Should().ContainSingle();
    }

    [Fact]
    public void TheShellsForm_GoesThroughThePauseWhetherItsCheckPassesOrFails()
    {
        // Arrange & Act
        var (parameters, step) = ShellMarkup.Read();

        // Assert
        parameters.Should().Contain(nameof(Form<BaseSearchOptions>.OnFinish), step);
        parameters.Should().Contain(nameof(Form<BaseSearchOptions>.OnFinishFailed), step);
    }

    [Fact]
    public void EveryForm_IsDrawnInTheShell()
    {
        // Arrange & Act
        var forms = new RenderFragment[]
        {
            TextMarkup.Of(),
            MediaMarkup.Of(),
            CallMarkup.Of(),
        };

        // Assert
        foreach (var form in forms)
            FirstComponent(form).Should().Be<SearchFormShell>();
    }

    private static EditContext CheckedContext(BaseSearchOptions options)
    {
        var context = new EditContext(options);
        context.EnableDataAnnotationsValidation(new ServiceCollection().BuildServiceProvider());
        return context;
    }

    private sealed class StepProbe : SearchFormShellComponent
    {
        public StepProbe(TextSearchOptions options)
        {
            SearchOptions = options;
            OnFinish = new EventCallback(null, () => Searched.Add(options.DateRange));
        }

        public List<DateTime?[]?> Searched { get; } = [];

        public Task Submit(EditContext form) => OnSubmittedAsync(form);
    }

    private sealed class TextMarkup : TextSearchForm
    {
        public static RenderFragment Of() => new TextMarkup { SearchOptions = new TextSearchOptions() }.BuildRenderTree;
    }

    private sealed class MediaMarkup : MediaSearchForm
    {
        public static RenderFragment Of() => new MediaMarkup { SearchOptions = new MediaSearchOptions() }.BuildRenderTree;
    }

    private sealed class CallMarkup : CallSearchForm
    {
        public static RenderFragment Of() => new CallMarkup { SearchOptions = new CallSearchOptions() }.BuildRenderTree;
    }

    private sealed class ShellMarkup : SearchFormShell
    {
        public static (Dictionary<string, object>, EventCallback<EditContext>) Read()
        {
            var shell = new ShellMarkup { SearchOptions = new TextSearchOptions(), Authors = [] };
            return (FormParameters(shell.BuildRenderTree), EventCallback.Factory.Create<EditContext>(shell, shell.OnSubmittedAsync));
        }
    }

#pragma warning disable BL0006 // Without a browser, the render tree is the only place the form's parameters can be read.
    // The form sits in the content of the components around it: their content is rendered in turn until the form shows.
    private static Dictionary<string, object> FormParameters(RenderFragment build)
    {
        var tree = new RenderTreeBuilder();
        build(tree);
        var frames = tree.GetFrames();
        var component = frames.Array
            .Take(frames.Count)
            .SkipWhile(frame => frame.FrameType != RenderTreeFrameType.Component)
            .ToList();
        var parameters = component
            .Skip(1)
            .TakeWhile(frame => frame.FrameType == RenderTreeFrameType.Attribute)
            .ToDictionary(frame => frame.AttributeName, frame => frame.AttributeValue);

        var type = component[0].ComponentType;
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Form<>)
            ? parameters
            : FormParameters((RenderFragment)parameters[nameof(Card.ChildContent)]);
    }

    private static Type FirstComponent(RenderFragment build)
    {
        var tree = new RenderTreeBuilder();
        build(tree);
        var frames = tree.GetFrames();
        return frames.Array.Take(frames.Count).First(frame => frame.FrameType == RenderTreeFrameType.Component).ComponentType;
    }
#pragma warning restore BL0006
}
