using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;

using Serilog;
using Serilog.Events;

using System.Globalization;

namespace MultiMessengerAnalytics.DemoExport;

/// <summary>Writes the made-up world of <c>tests/TestData</c>, all in English, as Telegram Desktop's export, so the app can be
/// shown on chats that are no one's: the file is imported through Telegram → Import an export. The same seed and size give the
/// same file. Or makes the data folder the app has after that import (<see cref="DemoDataFolder"/>).</summary>
public static class Program
{
    private const string Usage = """
        Writes a made-up Telegram Desktop export (result.json) for a demo of the app, or makes a data folder that
        already holds it.

        Usage: dotnet run --project tests/DemoExport -- [--out <file> | --data <folder>] [--size Small|Large] [--seed <number>]

          --out   where to write the file, which must not exist yet; result.json in the current folder by default
          --data  where to make a data folder instead: the export is imported, the first setup done and Global
                  statistics counted. The folder must be empty or not exist yet
          --size  Large (default) looks lived in; Small imports in a moment
          --seed  another number makes up another world than the one the tests walk
        """;

    public static async Task<int> Main(string[] args)
    {
        if (args.Any(arg => arg is "--help" or "-h"))
        {
            Console.WriteLine(Usage);
            return 0;
        }

        if (Options.Parse(args) is not { } options)
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var world = WorldGenerator.Create(options.Seed, options.Size, WorldLanguages.English);
        if (options.Data is { } folder)
            return await PrepareDataFolderAsync(world, Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder))).ConfigureAwait(false);

        return WriteExport(world, new FileInfo(Path.GetFullPath(options.Out ?? TelegramDesktopExport.FileName)));
    }

    private static int WriteExport(World world, FileInfo file)
    {
        if (file.Exists)
        {
            Console.Error.WriteLine($"{file.FullName} exists already. Name another file with --out: this command never writes over one.");
            return 2;
        }

        file.Directory?.Create();
        using (var stream = file.Create())
            TelegramDesktopExport.Write(world, stream);

        file.Refresh();
        Console.WriteLine(Describe(world, file));
        Console.WriteLine("Every person, chat and message in it is made up. Import it in the app: Telegram → Import an export.");
        return 0;
    }

    private static async Task<int> PrepareDataFolderAsync(World world, string folder)
    {
        if (!DemoDataFolder.IsFree(folder))
        {
            Console.Error.WriteLine($"{folder} is not empty. Name an empty folder or one that does not exist yet: this command never writes over data.");
            return 2;
        }

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Warning()
            .WriteTo.Console(standardErrorFromLevel: LogEventLevel.Verbose, formatProvider: CultureInfo.InvariantCulture)
            .CreateLogger();
        try
        {
            var demo = await DemoDataFolder.PrepareAsync(folder, world).ConfigureAwait(false);
            Console.WriteLine(Describe(demo, folder));
            Console.WriteLine("Every person, chat and message in it is made up. Open the app on it; src/Web/Web.csproj in its place asks to choose Continue as:");
            Console.WriteLine($"dotnet run --project src/Desktop/Desktop.csproj -- --Storage:RootDirectory=\"{folder}\"");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"The data folder was not made, and nothing is left of it: {exception.Message}");
            Log.Error(exception, "The preparation failed");
            return 1;
        }
        finally
        {
            await Log.CloseAndFlushAsync().ConfigureAwait(false);
        }
    }

    private static string Describe(PreparedDemo demo, string folder) => string.Create(
        CultureInfo.InvariantCulture,
        $"Made {folder}: {demo.Summary.PrivateChats} private chats, {demo.Summary.Groups} groups, {demo.Summary.Channels} channels, {demo.Summary.Messages:N0} messages; Global statistics counts {demo.GlobalPrivateChats} private chats and {demo.GlobalGroups} groups.");

    // Counted as the import's summary counts them, calls among the messages, so the two numbers agree.
    private static string Describe(World world, FileInfo file)
    {
        var privateChats = world.Chats.Count(chat => chat.Kind is ChatKind.Private or ChatKind.Bot or ChatKind.Self);
        var groups = world.Chats.Count(chat => chat.Kind == ChatKind.Group);
        var channels = world.Chats.Count(chat => chat.Kind == ChatKind.Channel);
        var messages = world.Chats.Sum(chat => chat.History.Count(entry => entry is Message or Call));
        var lastDay = world.Chats.SelectMany(chat => chat.History).Max(entry => entry.AtUtc);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Wrote {file.FullName} ({file.Length / 1024.0 / 1024.0:0.0} MB): {privateChats} private chats, {groups} groups, {channels} channels, {messages:N0} messages up to {lastDay:d MMM yyyy}.");
    }

    /// <param name="Out">Null unless named, as <paramref name="Data"/>: only one of them may be.</param>
    private sealed record Options(string? Out, string? Data, WorldSize Size, int Seed)
    {
        public static Options? Parse(string[] args)
        {
            var options = new Options(Out: null, Data: null, WorldSize.Large, WorldGenerator.StandardSeed);
            for (var i = 0; i < args.Length; i += 2)
            {
                if (i + 1 >= args.Length)
                    return null;

                var value = args[i + 1];
                switch (args[i])
                {
                    case "--out":
                        options = options with { Out = value };
                        break;
                    case "--data":
                        options = options with { Data = value };
                        break;
                    case "--size" when Enum.TryParse<WorldSize>(value, ignoreCase: true, out var size) && Enum.IsDefined(size):
                        options = options with { Size = size };
                        break;
                    case "--seed" when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed):
                        options = options with { Seed = seed };
                        break;
                    default:
                        return null;
                }
            }

            return options is { Out: not null, Data: not null } ? null : options;
        }
    }
}
