namespace MultiMessengerAnalytics.Application.Utilities;

public static class TopEmojiLabel
{
    public static string Caption(long count) => $"used {NumberFormat.Quantity(count, "time")}";
}
