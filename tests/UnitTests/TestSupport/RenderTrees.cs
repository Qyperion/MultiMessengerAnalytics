using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

#pragma warning disable BL0006 // Without a browser, the render tree is the only place a component's parameters can be read.
internal static class RenderTrees
{
    /// <summary>The parameters of every component of the type, looked for in the content of the components around it as
    /// well.</summary>
    public static IReadOnlyList<IReadOnlyDictionary<string, object>> ParametersOf<TComponent>(RenderFragment build)
        where TComponent : IComponent
    {
        var builder = new RenderTreeBuilder();
        build(builder);
        var frames = builder.GetFrames();
        var all = frames.Array.Take(frames.Count).ToList();

        List<IReadOnlyDictionary<string, object>> found = [];
        for (var index = 0; index < all.Count; index++)
        {
            if (all[index].FrameType != RenderTreeFrameType.Component)
                continue;

            var parameters = all
                .Skip(index + 1)
                .TakeWhile(frame => frame.FrameType == RenderTreeFrameType.Attribute)
                .ToDictionary(frame => frame.AttributeName, frame => frame.AttributeValue);
            if (all[index].ComponentType == typeof(TComponent))
                found.Add(parameters);

            foreach (var content in parameters.Values.OfType<RenderFragment>())
                found.AddRange(ParametersOf<TComponent>(content));
        }

        return found;
    }
}
#pragma warning restore BL0006
