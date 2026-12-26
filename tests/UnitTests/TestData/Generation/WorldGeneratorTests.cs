using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestData.Generation;

public class WorldGeneratorTests
{
    private static readonly World SmallWorld = WorldGenerator.Create(WorldGenerator.StandardSeed);

    /// <summary>By what the world shows each kind of data, in its own terms.</summary>
    private static readonly Dictionary<ProviderData, Func<World, bool>> InTheWorld = new()
    {
        [ProviderData.PostCounters] = world => Messages(world).Any(message => message.Counters is not null),
        [ProviderData.Roster] = world => world.Chats.Any(chat => chat.Roster.Any(place => place.Rank != MemberRank.Member)),
        [ProviderData.CallKinds] = world => Entries<Call>(world).Any(call => call.Kind == CallKind.Video),
        [ProviderData.Edits] = world => Messages(world).Any(message => message.EditedAtUtc is not null),
        [ProviderData.ExactEdits] = world => Messages(world).Any(message => message.EditedAtUtc is not null && message.Reactions.Count > 0),
        [ProviderData.Albums] = world => Messages(world).Where(message => message.Album is not null).GroupBy(message => message.Album).Any(album => album.Count() > 1),
        [ProviderData.Forwards] = world => Messages(world).Any(message => message.Forwarded is not null),
        [ProviderData.ForwardDates] = world => Messages(world).Any(message => message.Forwarded is { } forward && forward.OriginalAtUtc < message.AtUtc),
        [ProviderData.ReplyLinks] = world => Messages(world).Any(message => message.Answers is not null),
        [ProviderData.TextEntities] = world => Messages(world).Any(message => message.Marks.Any(mark => mark.Kind is MarkKind.Link or MarkKind.Hashtag)),
        [ProviderData.MemberEvents] = world => Entries<GroupEvent>(world).Any(change => change.Change is GroupChange.Left or GroupChange.JoinedByLink),
        [ProviderData.MediaDetails] = world => Messages(world).Any(message => message.Attachment is { SizeBytes: > 0, Length: not null }),
        [ProviderData.PeopleContacts] = world => world.People.Skip(1).Any(person => person.Username is not null || person.Phone is not null),
        [ProviderData.DeclinedCalls] = world => Entries<Call>(world).Any(call => call.Outcome == CallOutcome.Declined),
        [ProviderData.CallDurations] = world => Entries<Call>(world).Any(call => call.Kind != CallKind.Group && call.Length > TimeSpan.Zero),
        [ProviderData.RosterJoins] = world => world.Chats.Any(chat => chat.Roster.Any(place => place.AddedBy is not null)),
        [ProviderData.Reactions] = world => Messages(world).Any(message => message.Reactions.Any(reaction => reaction.By.Count > 0)),
        [ProviderData.Seconds] = world => world.Chats.SelectMany(chat => chat.History).Any(entry => entry.AtUtc.Second != 0),
        [ProviderData.Calls] = world => Entries<Call>(world).Any(),
        [ProviderData.EditDates] = world => Messages(world).Any(message => message.EditedAtUtc > message.AtUtc),
        [ProviderData.ForwardSources] = world => Messages(world).Any(message => message.Forwarded?.From is not null),
        [ProviderData.StickerPacks] = world => Messages(world).Any(message => message.Attachment?.Sticker?.Pack is not null),
        [ProviderData.InlineBots] = world => Messages(world).Any(message => message.ViaBot is not null),
        [ProviderData.Polls] = world => Messages(world).Any(message => message.Attachment?.Poll is not null),
        [ProviderData.Formatting] = world => Messages(world).Any(message => message.Marks.Any(mark => mark.Kind is MarkKind.Bold or MarkKind.Italic or MarkKind.Code)),
    };

    [Fact]
    public void TheSameSeed_GivesTheSameFile_AndAnotherSeedAnother()
    {
        // Arrange
        var file = TelegramDesktopExport.Write(SmallWorld);

        // Act
        var again = TelegramDesktopExport.Write(WorldGenerator.Create(WorldGenerator.StandardSeed));
        var other = TelegramDesktopExport.Write(WorldGenerator.Create(WorldGenerator.StandardSeed + 1));

        // Assert
        again.Should().Equal(file);
        other.Should().NotEqual(file);
    }

    [Fact]
    public void TheWorldInEnglish_HoldsTheSameChats_AndNoLetterOfAnotherLanguage()
    {
        // Act
        var english = WorldGenerator.Create(WorldGenerator.StandardSeed, languages: WorldLanguages.English);
        var letters = Encoding.UTF8.GetString(TelegramDesktopExport.Write(english)).EnumerateRunes().Where(Rune.IsLetter);

        // Assert
        letters.Where(letter => !letter.IsAscii).Distinct().Should().BeEmpty();
        english.Chats.Select(chat => (chat.Id, chat.Kind, chat.Members.Count))
            .Should().Equal(SmallWorld.Chats.Select(chat => (chat.Id, chat.Kind, chat.Members.Count)));
        InTheWorld.Where(kind => !kind.Value(english)).Select(kind => kind.Key).Should().BeEmpty();
    }

    [Fact]
    public void TheLargeWorld_HasAboutTenTimesTheLinesOfTheSmallOne()
    {
        // Act
        var large = WorldGenerator.Create(WorldGenerator.StandardSeed, WorldSize.Large);

        // Assert
        (Lines(large) / (double)Lines(SmallWorld)).Should().BeInRange(7, 13);
    }

    [Fact]
    public void EveryKindOfData_HasAMessageInTheWorld()
    {
        // Arrange
        var kinds = Enum.GetValues<ProviderData>().Where(kind => kind != ProviderData.None);

        // Act
        var missing = kinds.Where(kind => !InTheWorld.TryGetValue(kind, out var shows) || !shows(SmallWorld));

        // Assert
        missing.Should().BeEmpty("a page built on a kind of data shows nothing without it; a new kind needs a way the world shows it");
    }

    [Fact]
    public void EveryKindOfAttachment_HasAMessageInTheWorld()
    {
        // Act
        var kinds = Messages(SmallWorld).Select(message => message.Attachment?.Kind).OfType<AttachmentKind>().Distinct();

        // Assert
        kinds.Should().BeEquivalentTo(Enum.GetValues<AttachmentKind>());
    }

    [Fact]
    public void EveryKindOfChatEvent_HappensInTheWorld()
    {
        // Act
        var kinds = Entries<ChatEvent>(SmallWorld).Select(happened => happened.Kind).Distinct();

        // Assert
        kinds.Should().BeEquivalentTo(Enum.GetValues<ChatEventKind>());
    }

    [Fact]
    public void TheWorld_SpansFourCalendarYears_AndEndsOnItsFixedDay()
    {
        // Act
        var times = SmallWorld.Chats.SelectMany(chat => chat.History).Select(entry => entry.AtUtc).ToList();

        // Assert
        times.Should().OnlyContain(at => at >= WorldGenerator.StartUtc && at <= WorldGenerator.EndUtc);
        times.Select(at => at.Year).Distinct().Should().BeEquivalentTo([2022, 2023, 2024, 2025]);
        times.Max().Should().BeAfter(WorldGenerator.EndUtc.AddDays(-7), "the last week of the world is not empty");
    }

    [Theory]
    [InlineData(23, 0)]
    [InlineData(3, 4)]
    public void TheRichChats_TalkAcrossTheHour_OnTheirPeoplesClock(int lastHourBefore, int firstHourAfter)
    {
        // Arrange
        var rich = SmallWorld.Chats.Where(chat => chat.Kind == ChatKind.Private).Take(2);

        // Act
        var crossings = rich.Select(chat => chat.History.Zip(chat.History.Skip(1))
            .Count(pair => KyivTime.ToLocal(pair.First.AtUtc).Hour == lastHourBefore && KyivTime.ToLocal(pair.Second.AtUtc).Hour == firstHourAfter));

        // Assert
        crossings.Should().OnlyContain(count => count >= 4, "every year has a talk across midnight and one across 04:00");
    }

    [Fact]
    public void TheRichChats_TalkOnEveryDayTheClockMoves()
    {
        // Arrange
        var days = Enumerable.Range(2022, 4).SelectMany(year => Enum.GetValues<ClockShift>().Select(shift => KyivTime.ShiftDay(year, shift)));

        // Act
        var talked = SmallWorld.Chats.Take(2).Select(chat => chat.History.Select(entry => DateOnly.FromDateTime(entry.AtUtc)).ToHashSet());

        // Assert
        talked.Should().OnlyContain(chatDays => days.All(chatDays.Contains));
    }

    [Fact]
    public void TheRichChats_GiveEachSideEnoughTextForAStyleFingerprint()
    {
        // Arrange
        var rich = SmallWorld.Chats.Take(2).Append(SmallWorld.Chats.Single(chat => chat.Name == WorldGenerator.SmallGroupName));

        // Act
        var textsByPerson = rich.SelectMany(chat => chat.Messages
            .Where(message => message.Text.Length > 0 && message.Attachment is null)
            .GroupBy(message => message.Author.FullName)
            .Select(person => (Chat: chat.Name, Person: person.Key, Texts: person.Count())));

        // Assert
        textsByPerson.Where(person => person.Texts < StatisticsConstants.Stylometry.MinTextMessagesPerSide).Should().BeEmpty();
    }

    [Fact]
    public void TheDailyChat_SpreadsItsTextsOverManyMoreLinesThanMessages()
    {
        // Arrange
        var texts = DailyChat.Messages.Where(message => message.Text.Length > 0).ToList();

        // Act
        var lines = texts.Sum(message => message.Text.Count(character => character == '\n') + 1);

        // Assert
        ((double)lines / texts.Count).Should().BeGreaterThan(1.3, "many people write a message over several lines");
    }

    [Fact]
    public void TheDailyChat_HasOneSideWritingManyShortMessages_AndTheOtherFewLongOnes()
    {
        // Act
        var sides = DailyChat.Messages.Where(message => message.Text.Length > 0).GroupBy(message => message.Author.Id)
            .ToDictionary(side => side.Key, side => (Count: side.Count(), Length: side.Average(message => message.Text.Length)));

        // Assert
        var (partner, owner) = (sides[WorldGenerator.DailyPartner.Id], sides[WorldGenerator.Owner.Id]);
        partner.Count.Should().BeGreaterThan(owner.Count * 3 / 2);
        owner.Length.Should().BeGreaterThan(partner.Length * 2);
    }

    [Fact]
    public void TheDailyChat_HasLivelyMonthsAndQuietOnes()
    {
        // Act
        List<int> months = [.. DailyChat.Messages.CountBy(message => (message.AtUtc.Year, message.AtUtc.Month)).Select(month => month.Value).Order()];

        // Assert
        months[months.Count * 3 / 4].Should().BeGreaterThanOrEqualTo(2 * months[months.Count / 4], "a chat talks in lively spells and quiet ones");
    }

    [Fact]
    public void ThePrivateChatsAndGroups_HoldLongMessages()
    {
        // Act
        var talks = SmallWorld.Chats.Where(chat => chat.Kind is ChatKind.Private or ChatKind.Group).SelectMany(chat => chat.Messages);

        // Assert
        talks.Should().Contain(message => message.Text.Length >= StatisticsConstants.Count.LongMessageMinLength);
    }

    [Fact]
    public void TheGroups_HaveFiveTwelveAndThirtyMembersWhoEachWrote_AndListThoseStillIn()
    {
        // Act
        var groups = SmallWorld.Chats.Where(chat => chat.Kind == ChatKind.Group).ToList();

        // Assert
        groups.Select(group => group.Messages.Select(message => message.Author.Id).Distinct().Count()).Should().Equal(5, 12, 30);
        groups.Select(group => group.Members.Count).Should().Equal(5, 12, 30);
        groups.Should().OnlyContain(group => group.Roster.Count(place => place.Rank == MemberRank.Creator) == 1);
        groups.SelectMany(group => group.History.OfType<GroupEvent>()).Select(change => change.Change).Distinct()
            .Should().BeEquivalentTo(Enum.GetValues<GroupChange>());
    }

    [Fact]
    public void TheWorld_HasEveryKindOfChat_ButOnesTheAppPassesOver()
    {
        // Act
        var kinds = SmallWorld.Chats.GroupBy(chat => chat.Kind).ToDictionary(group => group.Key, group => group.Count());

        // Assert
        kinds.Should().BeEquivalentTo(new Dictionary<ChatKind, int>
        {
            [ChatKind.Private] = 8,
            [ChatKind.Bot] = 1,
            [ChatKind.Self] = 1,
            [ChatKind.Group] = 3,
            [ChatKind.Channel] = 2,
        });
        SmallWorld.Chats.Should().NotContain(chat => chat.OwnerHasLeft);
        SmallWorld.Chats.Where(chat => chat.Kind == ChatKind.Channel).Select(chat => chat.SignsPosts).Should().BeEquivalentTo([true, false]);
    }

    private static Chat DailyChat => SmallWorld.Chats.Single(chat => chat.Name == WorldGenerator.DailyPartner.FullName);

    private static int Lines(World world) => world.Chats.Sum(chat => chat.History.Count);

    private static IEnumerable<Message> Messages(World world) => world.Chats.SelectMany(chat => chat.Messages);

    private static IEnumerable<T> Entries<T>(World world)
        where T : Entry => world.Chats.SelectMany(chat => chat.History.OfType<T>());
}
