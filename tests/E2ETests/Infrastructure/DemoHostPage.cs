using MultiMessengerAnalytics.DemoExport;
using MultiMessengerAnalytics.TestData.Generation;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A page of a visitor of the demo: a Web host started as one, over the prepared folder of the small world in
/// English: its chats have the ids of the world the other walks open.</summary>
public sealed class DemoHostPage : HostOfItsOwnPage
{
    private readonly PreparedFolder _prepared;

    public DemoHostPage(AppBrowser browser)
        : this(browser, new PreparedFolder())
    {
    }

    private DemoHostPage(AppBrowser browser, PreparedFolder prepared)
        : base(new AppHost(HostProject.Web, new Dictionary<string, string> { ["Demo__Enabled"] = "true" }, prepared.FillAsync), browser) =>
        _prepared = prepared;

    /// <summary>The rows of the folder that have changed since it was prepared, before the host first saw it.</summary>
    public IReadOnlyList<string> ChangedRows() => StoredRows.Changed(_prepared.Rows, StoredRows.Read(Host.DataDirectory));

    private sealed class PreparedFolder
    {
        public IReadOnlyDictionary<string, string> Rows { get; private set; } = new Dictionary<string, string>();

        public async Task FillAsync(string dataDirectory)
        {
            await DemoDataFolder.PrepareAsync(
                dataDirectory, WorldGenerator.Create(WorldGenerator.StandardSeed, languages: WorldLanguages.English));
            Rows = StoredRows.Read(dataDirectory);
        }
    }
}
