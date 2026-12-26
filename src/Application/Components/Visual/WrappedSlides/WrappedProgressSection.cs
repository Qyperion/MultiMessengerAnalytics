using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

/// <summary>A run of slides of one section in the deck's progress bar. The cover's has no title.</summary>
public sealed record WrappedProgressSection(string? Title, int First, int Count)
{
    public bool Holds(int index) => index >= First && index < First + Count;

    public static IReadOnlyList<WrappedProgressSection> Of(IReadOnlyList<WrappedSlideData> slides)
    {
        ArgumentNullException.ThrowIfNull(slides);

        var sections = new List<WrappedProgressSection>();
        for (int index = 0; index < slides.Count; index++)
        {
            var section = slides[index].Section;
            if (index > 0 && slides[index - 1].Section == section)
                sections[^1] = sections[^1] with { Count = sections[^1].Count + 1 };
            else
                sections.Add(new WrappedProgressSection(section?.Title, index, 1));
        }

        return sections;
    }
}
