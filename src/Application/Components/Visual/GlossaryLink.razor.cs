using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class GlossaryLinkComponent : ComponentBase
{
    [Parameter, EditorRequired] public GlossaryScope Scope { get; set; }

    protected string Href => AppRoutes.GlossaryFor(Scope);
}
