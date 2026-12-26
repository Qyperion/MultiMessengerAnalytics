using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public static class WrappedCss
{
    // A visual's first row rises with the visual itself, the frame's second block.
    private const int FirstRowOrder = 2;

    private const string StaggerStep = "60ms";

    public static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    public static string Order(int order) => string.Create(CultureInfo.InvariantCulture, $"--wr-order: {order};");

    public static string RowOrder(int index) => Order(FirstRowOrder + index);

    public static string Stagger(int baseSteps, int index) => string.Create(CultureInfo.InvariantCulture,
        $"animation-delay: calc({baseSteps} * var(--wr-step) + {index} * {StaggerStep});");
}
