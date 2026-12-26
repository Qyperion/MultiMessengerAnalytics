using Microsoft.Extensions.Configuration;

using MultiMessengerAnalytics.Application.Services.Export.Models;
using MultiMessengerAnalytics.Domain.Models;

using System.Reflection;
using System.Text.Json;

namespace MultiMessengerAnalytics.Benchmarks.Infrastructure;

public static class BenchmarkDataLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // Only user secrets: the environment variable is read on its own, under the name the README documents.
    private static IConfiguration Configuration => field ??= new ConfigurationBuilder()
        .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
        .Build();

    /// <summary>A dialog exported from the app when one is configured or lies in Data/messages.json, else the made-up
    /// daily chat of the generated world.</summary>
    public static BenchmarkData Load()
    {
        if (ConfiguredFilePath() is { } configured)
        {
            if (!File.Exists(configured))
            {
                throw new FileNotFoundException(
                    $"Benchmark data file not found at: {configured}\n\n" +
                    $"The path comes from the user secret Benchmark:DataPath or the variable BENCHMARK_DATA_PATH. Point it at a\n" +
                    $"dialog exported with the 'Export messages' button, or unset both to measure the generated chat.",
                    configured);
            }

            return FromFile(configured);
        }

        var dropped = Path.Combine(AppContext.BaseDirectory, "Data", "messages.json");
        if (File.Exists(dropped))
            return FromFile(dropped);

        Console.WriteLine(
            "No dialog export is configured, so the benchmarks measure a made-up chat: the daily chat of the generated world.\n" +
            "To measure your own, set the user secret Benchmark:DataPath or BENCHMARK_DATA_PATH to a dialog exported with\n" +
            "the 'Export messages' button, or drop it as tests/Benchmarks/Data/messages.json.");
        return GeneratedDialog.Load();
    }

    private static string? ConfiguredFilePath()
    {
        var secretsPath = Configuration["Benchmark:DataPath"];
        if (!string.IsNullOrEmpty(secretsPath))
            return secretsPath;

        var envPath = Environment.GetEnvironmentVariable("BENCHMARK_DATA_PATH");
        return string.IsNullOrEmpty(envPath) ? null : envPath;
    }

    private static BenchmarkData FromFile(string filePath)
    {
        var json = File.ReadAllText(filePath);
        var exportedDialog = JsonSerializer.Deserialize<ExportedDialog>(json, JsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize benchmark data");

        return ConvertToBenchmarkData(exportedDialog);
    }

    private static BenchmarkData ConvertToBenchmarkData(ExportedDialog exported)
    {
        var users = exported.Users.Select(u => new User
        {
            Id = u.Id,
            FirstName = u.FirstName,
            LastName = u.LastName
        }).ToList();

        var messages = exported.Messages.Select(m => new Message
        {
            MessageId = m.MessageId,
            FromId = m.FromId,
            Date = m.Date,
            Text = m.Text ?? string.Empty,
            IsForwarded = m.IsForwarded,
            Media = ParseMedia(m.MediaType),
            Call = ParseCall(m.CallType, m.CallDuration)
        }).ToList();

        return new BenchmarkData
        {
            DialogId = exported.DialogId,
            DialogName = exported.DialogName,
            Users = users,
            Messages = messages
        };
    }

    private static Media ParseMedia(string? mediaType)
    {
        if (string.IsNullOrEmpty(mediaType) || mediaType == "None")
            return new Media { Type = MediaType.None };

        if (Enum.TryParse<MediaType>(mediaType, out var type))
            return new Media { Type = type };

        return new Media { Type = MediaType.None };
    }

    private static Call ParseCall(string? callType, int? duration)
    {
        if (string.IsNullOrEmpty(callType) || !duration.HasValue)
            return new Call();

        if (Enum.TryParse<CallType>(callType, out var type))
            return new Call { Type = type, Duration = duration.Value };

        return new Call();
    }
}

public class BenchmarkData
{
    public required string DialogId { get; init; }
    public required string DialogName { get; init; }
    public required IReadOnlyCollection<User> Users { get; init; }
    public required IReadOnlyCollection<Message> Messages { get; init; }
}
