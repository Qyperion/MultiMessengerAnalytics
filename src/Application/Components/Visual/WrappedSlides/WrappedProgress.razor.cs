using Microsoft.AspNetCore.Components;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class WrappedProgressComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<WrappedProgressSection> Sections { get; set; } = default!;

    [Parameter] public int CurrentIndex { get; set; }

    /// <summary>The first slide of the section the user picked.</summary>
    [Parameter] public EventCallback<int> OnPick { get; set; }

    protected string? SegmentClass(int index) =>
        index < CurrentIndex ? "is-done" : index == CurrentIndex ? "is-current" : null;

    protected static string SectionStyle(WrappedProgressSection section) =>
        string.Create(CultureInfo.InvariantCulture, $"flex: {section.Count};");
}
