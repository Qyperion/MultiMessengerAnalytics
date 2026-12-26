using Serilog;
using Serilog.Debugging;
using Serilog.Events;

using System.Globalization;

namespace MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

public static class LoggerConfigurationBuilder
{
    /// <summary>A level's name or number as <see cref="LogEventLevel"/> defines it, or nothing, which is
    /// <see cref="LogEventLevel.Information"/>.</summary>
    public static bool IsLogLevel(string? value) => TryParse(value, out _);

    public static LogEventLevel ToLogLevel(string? logLevel) =>
        TryParse(logLevel, out var level) ? level : throw new FormatException($"'{logLevel}' is not a log level.");

    /// <summary>The level a sink writes from: the global level holds back whatever is below it.</summary>
    public static LogEventLevel SinkLevel(LoggerOptions settings, string sinkLevel) =>
        (LogEventLevel)Math.Max((int)ToLogLevel(settings.GlobalLogMinimumLevel), (int)ToLogLevel(sinkLevel));

    public static LoggerConfiguration Configure(LoggerConfiguration loggerConfiguration, LoggerOptions settings)
    {
        ApplyCommon(loggerConfiguration, ToLogLevel(settings.GlobalLogMinimumLevel));

        if (settings.IsEnabledConsoleLog)
            WriteToConsole(loggerConfiguration, ToLogLevel(settings.ConsoleLogMinimumLevel));

        if (settings.IsEnabledFileLog)
            WriteToFile(loggerConfiguration, ToLogLevel(settings.FileLogMinimumLevel), settings.LogFilePath);

        return loggerConfiguration;
    }

    private static bool TryParse(string? value, out LogEventLevel level)
    {
        level = LogEventLevel.Information;
        return string.IsNullOrEmpty(value) || (Enum.TryParse(value, ignoreCase: false, out level) && Enum.IsDefined(level));
    }

    internal static LoggerConfiguration ApplyCommon(LoggerConfiguration loggerConfiguration, LogEventLevel minimumLevel) =>
        loggerConfiguration
            .Filter.ByExcluding(CircuitDisconnectNoiseFilter.IsCircuitDisconnectNoise)
            .MinimumLevel.Is(minimumLevel)
            // Keep only framework warnings so LoggingMiddleware's line is the single request record; Hosting.Lifetime
            // stays at Information for the start-up banner.
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
            .MinimumLevel.Override("System", LogEventLevel.Warning);

    // Invariant: request logging runs after request localization, so the current culture would be the user's format.
    internal static LoggerConfiguration WriteToConsole(LoggerConfiguration loggerConfiguration, LogEventLevel minimumLevel)
    {
        SelfLog.Enable(Console.Error);
        return loggerConfiguration.WriteTo.Console(
            minimumLevel,
            LogConstants.OutputTemplate,
            formatProvider: CultureInfo.InvariantCulture);
    }

    internal static LoggerConfiguration WriteToFile(LoggerConfiguration loggerConfiguration, LogEventLevel minimumLevel, string filePath) =>
        loggerConfiguration.WriteTo.File(
            filePath,
            minimumLevel,
            LogConstants.OutputTemplate,
            formatProvider: CultureInfo.InvariantCulture,
            fileSizeLimitBytes: LogConstants.FileSizeLimitBytes,
            rollOnFileSizeLimit: true,
            retainedFileCountLimit: LogConstants.RetainedFileCountLimit);
}
