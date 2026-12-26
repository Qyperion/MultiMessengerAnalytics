using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Navigation;

public static class NavigationManagerExtensions
{
    extension(NavigationManager navigation)
    {
        public bool IsOnGlobalRunPage =>
            new Uri(navigation.Uri).AbsolutePath.Equals(AppRoutes.GlobalLoading, StringComparison.OrdinalIgnoreCase);
    }
}
