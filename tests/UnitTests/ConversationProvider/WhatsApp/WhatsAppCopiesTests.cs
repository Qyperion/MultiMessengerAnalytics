using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp;

/// <summary>Bare texts of groups, whose names only the files' own tell: a number at the end is a browser's or the
/// group's.</summary>
public class WhatsAppCopiesTests
{
    private const string First = "WhatsApp Chat with Team.txt";
    private const string Second = "WhatsApp Chat with Team (2).txt";

    private static readonly byte[] Team = Utf8(Lines("19.11.26, 20:21 - Alex: one", "19.11.26, 20:25 - Ostap: two", "19.11.26, 20:29 - Daria: three"));

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task TwoGroupsWhoseNamesDifferByANumber_StayTwo_InEitherOrder_WhetherTheOwnerIsKnown(bool isTeamFirst, bool isOwnerKnown)
    {
        // Arrange — the same minutes, and one line of the same words that another member wrote.
        var provider = await OpenAsync(isOwnerKnown);
        var other = Utf8(Lines("19.11.26, 20:21 - Mira: one", "19.11.26, 20:25 - Ostap: five", "19.11.26, 20:30 - Rae: six"));

        // Act
        await ImportAsync(provider, isTeamFirst ? [(First, Team), (Second, other)] : [(Second, other), (First, Team)]);

        // Assert
        (await GroupsOfAsync(provider)).Should().BeEquivalentTo([("Team", 3), ("Team (2)", 3)]);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task TwoFilesThatShareAMessage_AreOneGroup_InEitherOrder_WhetherTheOwnerIsKnown(bool isTeamFirst, bool isOwnerKnown)
    {
        // Arrange — of all the messages only the owner's is in both.
        var provider = await OpenAsync(isOwnerKnown);
        var later = Utf8(Lines("19.11.26, 20:25 - Ostap: two", "19.11.26, 20:40 - Rae: four", "19.11.26, 20:41 - Mira: five"));

        // Act
        await ImportAsync(provider, isTeamFirst ? [(First, Team), (Second, later)] : [(Second, later), (First, Team)]);

        // Assert
        (await GroupsOfAsync(provider)).Should().ContainSingle().Which.Title.Should().Be("Team");
    }

    [Fact]
    public async Task WhatTheSummarySaysOfAChat_IsSaidOnce_ForAllItsFiles()
    {
        // Arrange — a group of words no list knows, twice, and another one.
        var provider = await OpenAsync(isOwnerKnown: true);
        var chess = Utf8(Lines("19.11.26, 20:21 - Alex: e4", "19.11.26, 20:22 - Ostap: e5", "19.11.26, 20:23 - Rae: Nf3"));

        // Act
        var twice = await ReviewAsync(provider, [(First, Team), (Second, Team)]);
        var withAnother = await ReviewAsync(provider, [(First, Team), (Second, Team), ("WhatsApp Chat with Chess.txt", chess)]);

        // Assert
        twice.Summary.CutShort.Should().ContainSingle(kind => kind.Singular == UnreadEvents).Which.Count.Should().Be(1);
        withAnother.Summary.CutShort.Should().ContainSingle(kind => kind.Singular == UnreadEvents).Which.Count.Should().Be(2);
    }

    private const string UnreadEvents = "group whose joins and leaves the app does not read";

    [Theory]
    [InlineData("20.11.26, 10:00 - Alex: morning", true, true)]
    [InlineData("20.11.26, 10:00 - Mira: morning", true, false)]
    [InlineData("20.11.26, 10:00 - Alex: morning", false, true)]
    [InlineData("20.11.26, 10:00 - Mira: morning", false, false)]
    public async Task TwoFilesWhoseTimesDoNotMeet_AreOneGroup_OnlyWithAMemberInCommonBesidesTheOwner(string line, bool isOwnerKnown, bool isOneGroup)
    {
        // Arrange
        var later = Utf8(Lines(line, "20.11.26, 10:01 - Ostap: hi", "20.11.26, 10:02 - Rae: hey"));
        var teamFirst = await OpenAsync(isOwnerKnown);
        var teamLast = await OpenAsync(isOwnerKnown);

        // Act
        await ImportAsync(teamFirst, [(First, Team), (Second, later)]);
        await ImportAsync(teamLast, [(Second, later), (First, Team)]);

        // Assert
        (string, int)[] expected = isOneGroup ? [("Team", 6)] : [("Team", 3), ("Team (2)", 3)];
        (await GroupsOfAsync(teamFirst)).Should().BeEquivalentTo(expected);
        (await GroupsOfAsync(teamLast)).Should().BeEquivalentTo(expected);
    }

    [Theory]
    [InlineData("19.11.26, 20:29 - Daria: three", "Team")]
    [InlineData("19.11.26, 20:29 - Daria: another", "Team (2)")]
    public async Task AFileOverTheGroupKept_UpdatesItOnlyWhenItIsOfIt(string line, string expected)
    {
        // Arrange
        var provider = await OpenAsync(isOwnerKnown: true);
        await ImportAsync(provider, [(First, Team)]);

        // Act
        var review = await ReviewAsync(provider, [(Second, Utf8(Lines(line, "19.11.26, 20:35 - Rae: four")))]);

        // Assert
        var changes = review.Changes;
        changes.Updated.Concat(changes.Added).Select(chat => chat.Name).Should().Equal(expected);
        changes.Updated.Should().HaveCount(expected == "Team" ? 1 : 0);
    }

    [Fact]
    public async Task ACopyOfAChatWithAPersonWhoWroteNothing_IsThatChat()
    {
        // Arrange — nothing of the partner's tells the name.
        var provider = await OpenAsync(isOwnerKnown: true);
        const string kept = "WhatsApp Chat with Daria.txt";
        await ImportAsync(provider, [(kept, Utf8(Lines("19.11.26, 21:00 - Ostap: are you there", "19.11.26, 21:05 - Daria: yes")))]);

        // Act
        var review = await ReviewAsync(provider, [("WhatsApp Chat with Daria (1).txt", Utf8(Lines("20.11.26, 09:00 - Ostap: and now?")))]);

        // Assert
        review.Changes.Updated.Select(chat => chat.Name).Should().Equal("Daria");
        review.Changes.Added.Should().BeEmpty();
    }

    private static async Task<WhatsAppDataProvider> OpenAsync(bool isOwnerKnown)
    {
        var provider = await FileImports.OpenAsync(new WhatsAppDataProvider(new RecordingConversationProviderCache()));
        if (isOwnerKnown)
            await ImportAsync(provider, [("WhatsApp Chat with Alex.txt", Utf8(Lines("18.11.26, 09:00 - Alex: hi", "18.11.26, 09:01 - Ostap: hello")))]);

        return provider;
    }

    private static FileImportAuthProvider ChosenTogether((string Name, byte[] Content)[] files) =>
        new() { Files = new InMemoryChosenFiles(files), TimeZone = TestTimeZones.Kyiv };

    private static async Task<FileImportReviewAuthProvider> ReviewAsync(WhatsAppDataProvider provider, (string Name, byte[] Content)[] files) =>
        (await provider.GetNextAuthProvider(ChosenTogether(files), Cancellation)).Should().BeOfType<FileImportReviewAuthProvider>().Subject;

    private static async Task ImportAsync(WhatsAppDataProvider provider, (string Name, byte[] Content)[] files)
    {
        var step = await provider.GetNextAuthProvider(ChosenTogether(files), Cancellation);
        step = step switch
        {
            FileImportOwnerAuthProvider question => await provider.GetNextAuthProvider(
                question with { OwnerUserId = question.Authors.Single(author => author.Name == "Ostap").UserId }, Cancellation),
            FileImportReviewAuthProvider review => await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation),
            _ => step,
        };
        step.Should().BeOfType<FileImportedAuthProvider>();
    }

    private static async Task<IEnumerable<(string Title, int Messages)>> GroupsOfAsync(WhatsAppDataProvider provider) =>
        (await provider.GetUserConversations(Cancellation)).Chats.Select(chat => (chat.Title, chat.MessagesCount ?? 0));
}
