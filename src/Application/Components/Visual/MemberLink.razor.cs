using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class MemberLinkComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Name { get; set; } = string.Empty;

    [Parameter] public string? MemberId { get; set; }

    [CascadingParameter(Name = CascadeNames.MemberProfileLinks)]
    public MemberProfileLinks? ProfileLinks { get; set; }

    protected string? ProfileUrl => ProfileLinks?.UrlFor(MemberId);

    protected string? NamelessId => MemberDisplayName.NamelessIdOf(Name, MemberId);
}
