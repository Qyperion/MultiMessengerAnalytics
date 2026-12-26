using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

using System.Collections.Concurrent;
using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Service;

public class UpgradedGroupHistoryTests
{
    private const int FirstOldId = 5_000;

    // A chat as Telegram pages it: newest first, below the anchor and above the minimum, its count always the whole one.
    private static Func<HistoryRequest, Task<HistoryPart>> Chat(IReadOnlyList<int> ids) => request =>
    {
        List<DtoMessage> page = [.. ids
            .Where(id => (request.AnchorId == 0 || id <= request.AnchorId) && id > request.MinId)
            .OrderDescending()
            .Skip(request.Offset)
            .Take(request.Limit)
            .Select(id => new DtoMessage { MessageId = id.ToString(CultureInfo.InvariantCulture) })];
        return Task.FromResult(new HistoryPart(page, page.Count, ids.Count));
    };

    private static int[] Ids(int first, int count) => [.. Enumerable.Range(first, count)];

    private static IEnumerable<int> Joined(IEnumerable<int> own, IEnumerable<int> old) =>
        own.OrderDescending().Concat(old.OrderDescending().Select(id => id - 1_000_000_000));

    private static async Task<List<int[]>> PagesAsync(
        int[] own, int[] old, int? lastMessageId, int pages, int minId = 0, ConcurrentDictionary<int, int>? ownCounts = null)
    {
        ownCounts ??= [];
        var read = new List<int[]>();
        for (var page = 0; page < pages; page++)
        {
            var messages = await UpgradedGroupHistory.ReadPageAsync(
                lastMessageId, page * ProviderLimits.MessagePageSize, minId, Chat(own), Chat(old), ownCounts);
            read.Add([.. messages.Select(message => int.Parse(message.MessageId, CultureInfo.InvariantCulture))]);
        }

        return read;
    }

    [Theory]
    [InlineData(230, 150)]
    [InlineData(200, 150)]
    [InlineData(1, 434)]
    [InlineData(50, 20)]
    [InlineData(0, 120)]
    [InlineData(120, 0)]
    public async Task ReadPageAsync_GivesTheTwoChatsAsOne_EveryPageFullButTheLast(int ownCount, int oldCount)
    {
        // Arrange
        var own = Ids(1, ownCount);
        var old = Ids(FirstOldId, oldCount);
        var pages = (ownCount + oldCount + ProviderLimits.MessagePageSize - 1) / ProviderLimits.MessagePageSize;

        // Act
        var read = await PagesAsync(own, old, ownCount == 0 ? null : ownCount, pages);

        // Assert
        read.SelectMany(page => page).Should().Equal(Joined(own, old));
        read.SkipLast(1).Should().OnlyContain(page => page.Length == ProviderLimits.MessagePageSize);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(250)]
    public async Task ReadPageAsync_MessagesWrittenAfterTheAnchor_MoveNoPage(int arrivedSince)
    {
        // Arrange
        const int anchor = 130;
        var old = Ids(FirstOldId, 220);

        // Act
        var read = await PagesAsync(Ids(1, anchor + arrivedSince), old, anchor, pages: 4);

        // Assert
        read.SelectMany(page => page).Should().Equal(Joined(Ids(1, anchor), old));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    [InlineData(250)]
    public async Task ReadPageAsync_PastTheSupergroupsOwnMessages_AsksTheOldChatAlone(int ownCount)
    {
        // Arrange
        const int pages = 30;
        const int ofTheMeetingPage = 3;
        var requests = 0;
        var own = Counted(Chat(Ids(1, ownCount)));
        var old = Counted(Chat(Ids(FirstOldId, pages * ProviderLimits.MessagePageSize)));
        var ownCounts = new ConcurrentDictionary<int, int>();

        // Act
        for (var page = 0; page < pages; page++)
            await UpgradedGroupHistory.ReadPageAsync(ownCount, page * ProviderLimits.MessagePageSize, minId: 0, own, old, ownCounts);

        // Assert
        requests.Should().BeLessThanOrEqualTo(pages + ofTheMeetingPage);

        Func<HistoryRequest, Task<HistoryPart>> Counted(Func<HistoryRequest, Task<HistoryPart>> chat) => request =>
        {
            requests++;
            return chat(request);
        };
    }

    [Fact]
    public async Task ReadPageAsync_DownloadedAgainAfterDeletions_GivesWhatIsLeft_WithNoGap()
    {
        // Arrange
        const int anchor = 230;
        var old = Ids(FirstOldId, 220);
        var ownCounts = new ConcurrentDictionary<int, int>();
        await PagesAsync(Ids(1, anchor), old, anchor, pages: 5, ownCounts: ownCounts);
        int[] left = [.. Ids(1, anchor).Where(id => id % 2 == 0)];

        // Act
        var read = await PagesAsync(left, old, anchor, pages: 4, ownCounts: ownCounts);

        // Assert
        read.SelectMany(page => page).Should().Equal(Joined(left, old));
    }

    [Fact]
    public async Task ReadPageAsync_WithNoAnchor_CountsTheMessagesThatArriveBetweenDownloads()
    {
        // Arrange
        var old = Ids(FirstOldId, 150);
        var ownCounts = new ConcurrentDictionary<int, int>();
        await PagesAsync(Ids(1, 50), old, lastMessageId: null, pages: 2, ownCounts: ownCounts);

        // Act
        var read = await PagesAsync(Ids(1, 150), old, lastMessageId: null, pages: 3, ownCounts: ownCounts);

        // Assert
        read.SelectMany(page => page).Should().Equal(Joined(Ids(1, 150), old));
    }

    [Fact]
    public async Task ReadPageAsync_AnchorInTheOldChat_ReadsItAlone()
    {
        // Arrange — a supergroup whose own history is cleared.
        var old = Ids(FirstOldId, 150);
        const int newestKnown = FirstOldId + 139 - 1_000_000_000;

        // Act
        var read = await PagesAsync([], old, newestKnown, pages: 2);

        // Assert
        read.SelectMany(page => page).Should().Equal(Joined([], old.Take(140)));
    }

    [Fact]
    public async Task ReadPageAsync_NewMessagesAlone_NeverReachTheOldChat_UnlessTheNewestKeptIsThere()
    {
        // Arrange
        var own = Ids(1, 30);
        var old = Ids(FirstOldId, 10);

        // Act
        var aboveOwn = await PagesAsync(own, old, lastMessageId: 30, pages: 1, minId: 25);
        var aboveOld = await PagesAsync(own, old, lastMessageId: 30, pages: 1, minId: FirstOldId + 7 - 1_000_000_000);

        // Assert
        aboveOwn[0].Should().Equal(30, 29, 28, 27, 26);
        aboveOld[0].Should().Equal(Joined(own, [FirstOldId + 8, FirstOldId + 9]));
    }

    [Fact]
    public async Task ReadPageAsync_NoOldChat_GivesTheSupergroupsOwnPage()
    {
        // Act
        var messages = await UpgradedGroupHistory.ReadPageAsync(20, offset: 0, minId: 0, Chat(Ids(1, 20)), readOldChat: null, ownCounts: []);

        // Assert
        messages.Should().HaveCount(20);
    }

    [Fact]
    public void Shifted_MovesTheMessageAndThoseItPointsAt_AndTheIdLeadsBackToTheOldChat()
    {
        // Arrange
        var message = new DtoMessage
        {
            MessageId = "123456",
            ReplyToMessageId = "123400",
            ServiceEvent = new DtoServiceEvent { Kind = DtoServiceEventKind.Pinned, TargetMessageId = "123000" },
        };

        // Act
        var shifted = UpgradedGroupHistory.Shifted(message);

        // Assert
        shifted.MessageId.Should().Be("-999876544", "Telegram Desktop exports the message under this id");
        shifted.ReplyToMessageId.Should().Be("-999876600");
        shifted.ServiceEvent!.TargetMessageId.Should().Be("-999877000");
        UpgradedGroupHistory.IsOfOldChat(-999876544).Should().BeTrue();
        UpgradedGroupHistory.ToOldChatId(-999876544).Should().Be(123456);
    }
}
