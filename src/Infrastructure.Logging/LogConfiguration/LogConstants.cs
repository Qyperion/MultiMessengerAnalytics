namespace MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

public static class LogConstants
{
    public const string OutputTemplate = "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff} {Level:u3}] {Message}{NewLine}{Exception}";

    public const long FileSizeLimitBytes = 50_000_000;

    public const int RetainedFileCountLimit = 7;
}
