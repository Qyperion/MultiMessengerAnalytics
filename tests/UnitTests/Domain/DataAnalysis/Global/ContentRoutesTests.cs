using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public class ContentRoutesTests
{
    private const string OwnerId = "me";

    private static readonly DateTime Day = new(2024, 5, 1, 12, 0, 0, DateTimeKind.Utc);

    private static ChatSummary Chat(string id, DialogKind kind = DialogKind.Private) => Summaries.Chat(id, kind: kind);

    private static ChatSummary WithItems(ChatSummary chat, params (long Key, int Days, bool IsOwner)[] items) => chat with
    {
        SharedItems = [.. items.Select(item => new ChatSummarySharedItem { Key = item.Key, Date = Day.AddDays(item.Days), IsOwner = item.IsOwner })],
    };

    private static ChatSummary WithSources(ChatSummary chat, params (string Name, string? UserId, int Count)[] sources) => chat with
    {
        OwnerForwardSources = [.. sources.Select(source => new ChatSummaryForwardSource { Name = source.Name, SourceUserId = source.UserId, Count = source.Count })],
    };

    [Fact]
    public void AnItemSentOnWithinTheWindow_IsARoute_ALaterOneIsNot()
    {
        // Arrange — item 1 goes on two days after it came, item 2 ten days after.
        var summaries = new[]
        {
            WithItems(Chat("ann"), (1, 0, false), (2, 0, false)),
            WithItems(Chat("g", DialogKind.Group), (1, 2, true), (2, 10, true)),
        };

        // Act
        var routes = new ContentRoutes(summaries, OwnerId);

        // Assert
        routes.RoutesCount.Should().Be(1);
        routes.AuthorRoutesCount.Should().Be(0);
        routes.Routes.Should().ContainSingle().Which.Should().Be(new ContentRoute(
            new ContentChat(DialogKind.Private, "ann"), new ContentChat(DialogKind.Group, "g"), 1));
    }

    [Fact]
    public void AForwardOfSomeonesOwnMessage_RoutesFromTheirPrivateChat_WheneverItWasSent()
    {
        // Arrange — Bob's messages sent on to the group and back into Bob's own chat; Carol has no private chat.
        var summaries = new[]
        {
            WithSources(Chat("bob"), ("Bob", "bob", 2)),
            WithSources(Chat("g", DialogKind.Group), ("Bob", "bob", 3), ("Carol", "carol", 4)),
        };

        // Act
        var routes = new ContentRoutes(summaries, OwnerId);

        // Assert
        routes.AuthorRoutesCount.Should().Be(3);
        routes.RoutesCount.Should().Be(3);
        routes.Routes.Should().ContainSingle().Which.Should().Be(new ContentRoute(
            new ContentChat(DialogKind.Private, "bob"), new ContentChat(DialogKind.Group, "g"), 3));
        routes.Suppliers.Should().ContainSingle().Which.Chat.DialogId.Should().Be("bob");
    }

    [Fact]
    public void MyOwnForwards_StayOutOfThePassedOnTableAndOfTheRoutes()
    {
        // Arrange — the owner's chat with themself exists, so only the owner rule keeps it from being a route.
        var summaries = new[]
        {
            WithSources(Chat(OwnerId), ("Me", OwnerId, 1)),
            WithSources(Chat("g", DialogKind.Group), ("Me", OwnerId, 5), ("News", null, 2)),
            WithSources(Chat("h", DialogKind.Group), ("Me", OwnerId, 2)),
        };

        // Act
        var routes = new ContentRoutes(summaries, OwnerId);

        // Assert
        routes.PassedOn.Should().ContainSingle().Which.Name.Should().Be("News");
        var own = routes.OwnForwards.Should().NotBeNull().And.Subject.As<PassedOnSource>();
        own.Forwards.Should().Be(8);
        own.Chats.Should().Be(3);
        own.TopChat.Should().Be(new ContentChat(DialogKind.Group, "g"));
        own.TopChatForwards.Should().Be(5);
        routes.AuthorRoutesCount.Should().Be(0);
        routes.Routes.Should().BeEmpty();
    }

    [Fact]
    public void WithoutAKnownOwner_MyForwardsCountAsAnyonesSource()
    {
        // Arrange
        var summaries = new[] { WithSources(Chat("g", DialogKind.Group), ("Me", OwnerId, 5)) };

        // Act
        var routes = new ContentRoutes(summaries, ownerUserId: null);

        // Assert
        routes.OwnForwards.Should().BeNull();
        routes.PassedOn.Should().ContainSingle().Which.Forwards.Should().Be(5);
    }

    [Fact]
    public void HiddenAuthors_OfEveryChat_AreOneSourceThatSaysItIsHidden()
    {
        // Arrange
        static ChatSummaryForwardSource Hidden(int count) => new() { Name = "Hidden source", IsHidden = true, Count = count };
        var summaries = new[]
        {
            Chat("g", DialogKind.Group) with { OwnerForwardSources = [Hidden(3)] },
            Chat("ann") with { OwnerForwardSources = [Hidden(1), new ChatSummaryForwardSource { Name = "Hidden source", Count = 2 }] },
        };

        // Act
        var routes = new ContentRoutes(summaries, OwnerId);

        // Assert
        routes.PassedOn.Select(source => (source.Name, source.IsHidden, source.Forwards, source.Chats))
            .Should().Equal(("Hidden source", true, 4, 2), ("Hidden source", false, 2, 1));
    }

    [Fact]
    public void Sources_GoByAccount_SoARenameStaysOneRowAndNamesakesTwo()
    {
        // Arrange — Bob renamed between chats; two different people called Ann.
        var summaries = new[]
        {
            WithSources(Chat("g", DialogKind.Group), ("Bob", "bob", 3), ("Ann", "ann-1", 1)),
            WithSources(Chat("h", DialogKind.Group), ("Bobby", "bob", 1), ("Ann", "ann-2", 2)),
        };

        // Act
        var routes = new ContentRoutes(summaries, OwnerId);

        // Assert
        routes.PassedOn.Select(source => (source.Name, source.Forwards, source.Chats))
            .Should().Equal(("Bob", 4, 2), ("Ann", 2, 1), ("Ann", 1, 1));
    }

    [Fact]
    public void TheEndLists_KeepTheBusiestChats_AndCountEveryChatAtTheirEnd()
    {
        // Arrange — twelve items from Ann, each sent on to a group of its own.
        var summaries = new[]
        {
            WithItems(Chat("ann"), [.. Enumerable.Range(1, 12).Select(key => ((long)key, 0, false))]),
        }.Concat(Enumerable.Range(1, 12).Select(key => WithItems(Chat($"g{key}", DialogKind.Group), (key, 1, true))));

        // Act
        var routes = new ContentRoutes(summaries, OwnerId);

        // Assert
        routes.Suppliers.Should().ContainSingle();
        routes.SuppliersCount.Should().Be(1);
        routes.Recipients.Should().HaveCount(ContentRoutes.TopEndsCount);
        routes.RecipientsCount.Should().Be(12);
    }
}
