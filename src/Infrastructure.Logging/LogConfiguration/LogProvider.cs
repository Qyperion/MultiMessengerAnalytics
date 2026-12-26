using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

public static class LogProvider
{
    public static Logger CreateStandardLogger()
    {
        var loggerConfiguration = LoggerConfigurationBuilder.ApplyCommon(new LoggerConfiguration(), LogEventLevel.Debug);
        return LoggerConfigurationBuilder.WriteToConsole(loggerConfiguration, LogEventLevel.Debug).CreateLogger();
    }

    /// <summary>Of a logger for the start, until the host's own takes its place: create it as a bootstrap logger, so
    /// the host's logger takes over its file rather than finding it held.</summary>
    public static LoggerConfiguration BootstrapFileLogger(string logFilePath)
    {
        var directory = Path.GetDirectoryName(logFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        var loggerConfiguration = LoggerConfigurationBuilder.ApplyCommon(new LoggerConfiguration(), LogEventLevel.Information);
        LoggerConfigurationBuilder.WriteToConsole(loggerConfiguration, LogEventLevel.Information);
        return LoggerConfigurationBuilder.WriteToFile(loggerConfiguration, LogEventLevel.Information, logFilePath);
    }
}
