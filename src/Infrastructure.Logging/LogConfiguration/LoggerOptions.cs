namespace MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

public record LoggerOptions
{
    public bool IsEnabledConsoleLog { get; set; }
    public bool IsEnabledFileLog { get; set; }

    public string GlobalLogMinimumLevel { get; set; } = string.Empty;
    public string ConsoleLogMinimumLevel { get; set; } = string.Empty;
    public string FileLogMinimumLevel { get; set; } = string.Empty;

    public string LogFilePath { get; set; } = "diagnostics.log";
}
