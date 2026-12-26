using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>Beside a forward source whose authors hid who they are, so its row is not read as one person or channel.</summary>
public class HiddenSourceMarkComponent : ComponentBase
{
    protected const string Explanation = "Origin hidden by the sender's privacy settings.";
}
