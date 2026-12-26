using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application;

public class RoutesComponent : ComponentBase
{
    [Inject]
    protected DemoMode DemoMode { get; set; } = default!;

    protected bool IsClosed(Type page) => DemoMode.IsOn && !DemoPages.IsOpen(page);
}
