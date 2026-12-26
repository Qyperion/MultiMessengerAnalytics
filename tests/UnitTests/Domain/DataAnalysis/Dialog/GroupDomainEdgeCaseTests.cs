using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Dialog;

public sealed class GroupDomainEdgeCaseTests
{
    private const string GhostId = "ghost";

    private static readonly DateTime Day0 = new(2023, 3, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Day1 = new(2023, 3, 2, 9, 0, 0, DateTimeKind.Utc);

    private static (IReadOnlyList<Message> Messages, List<User> Users) BuildFixture()
    {
        var users = new List<User>
        {
            new() { Id = "k1", FirstName = "Kira", LastName = "One" },
            new() { Id = "k2", FirstName = "Kai", LastName = "Two" },
            new() { Id = "k3", FirstName = "Kim", LastName = "Three" },
        };

        var messages = new List<Message>
        {
            TestMessages.Text("m1", "k1", Day0.AddMinutes(0), "hello everyone"),
            TestMessages.Text("m2", "k2", Day0.AddMinutes(1), "hi there, glad to be here"),
            TestMessages.Text("m3", GhostId, Day0.AddMinutes(2), "i am not in the roster but i talk a lot"),
            TestMessages.Service("m4", Day0.AddMinutes(3)),
            TestMessages.Text("m5", "k3", Day0.AddMinutes(4), "welcome aboard"),
            TestMessages.Text("m6", "k1", Day0.AddMinutes(5), "what is the plan for today?"),

            TestMessages.Text("m7", "k2", Day1.AddMinutes(0), "good morning all"),
            TestMessages.Text("m8", GhostId, Day1.AddMinutes(1), "back again with more to say here"),
            TestMessages.Text("m9", "k3", Day1.AddMinutes(2), "let us start the standup"),
            TestMessages.Service("m10", Day1.AddMinutes(3)),
            TestMessages.Text("m11", "k1", Day1.AddMinutes(4), "agreed, sounds good to me"),
            TestMessages.Text("m12", "k2", Day1.AddMinutes(5), "done, talk later"),
        };

        return (messages, users);
    }

    private static DialogAnalysisResult Build()
    {
        var (messages, users) = BuildFixture();
        return new DialogAnalysisResult("edge", "Edge group", messages, users,
            new StatisticsConfiguration(), DialogKind.Group);
    }

    [Fact]
    public void UnknownAuthor_SurfacesAsDeletedAccount_WithoutInflatingTheRoster()
    {
        // Arrange & Act
        var stats = Build();

        // Three roster members plus the unresolved "ghost"; no phantom for the service messages.

        // Assert
        stats.Users.Should().HaveCount(4);
        stats.UsersStatistics.Should().HaveCount(5);

        var ghost = stats.Users.Single(u => u.Id == GhostId);
        ghost.FullName.Should().Be(User.DeletedAccountName);
    }

    [Fact]
    public void ServiceMessages_CountNowhere_AndGetNoOwnScope()
    {
        // Arrange
        var (messages, _) = BuildFixture();
        var stats = Build();

        // Act
        int serviceMessages = messages.Count(m => string.IsNullOrEmpty(m.FromId));

        // Assert
        serviceMessages.Should().Be(2);

        stats.UsersStatistics[0].CountStatistics.MessagesCount.Should().Be(messages.Count - serviceMessages);
        stats.UsersStatistics.Skip(1).Sum(s => s.CountStatistics.MessagesCount)
            .Should().Be(messages.Count - serviceMessages);

        stats.UsersStatistics.Skip(1).Should().AllSatisfy(s =>
            string.IsNullOrEmpty(s.MemberId).Should().BeFalse());
    }

    [Fact]
    public void ServiceMessages_MakeNoDayOfTheWhole_NorItsBiggestDay()
    {
        // Arrange
        var users = new List<User> { new() { Id = "k1", FirstName = "Kira" }, new() { Id = "k2", FirstName = "Kai" } };
        var messages = new List<Message>
        {
            TestMessages.Service("e1", Day0, new MessageServiceAction { Type = MembershipEventType.Joined, AffectedUserIds = ["k2"] }),
            TestMessages.Service("e2", Day0.AddMinutes(1), new MessageServiceAction { Type = MembershipEventType.TitleChanged, NewTitle = "Hike" }),
            TestMessages.Text("m1", "k1", Day0.AddMinutes(2), "welcome"),
            TestMessages.Text("m2", "k1", Day1, "who is coming"),
            TestMessages.Text("m3", "k2", Day1.AddMinutes(1), "me"),
            TestMessages.Service("e3", Day1.AddDays(1), new MessageServiceAction { Type = MembershipEventType.Left, AffectedUserIds = ["k2"] }),
        };

        // Act
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Assert
        stats.WholeDialogStatistics.CountStatistics.MessagesCount.Should().Be(3);
        stats.WholeDialogStatistics.DateStatistics.DaysWithMessages.Should().Be(2);
        stats.WholeDialogStatistics.DateStatistics.LastMessageDate.Should().Be(Day1.AddMinutes(1));
        stats.Highlights.BiggestDay!.MessagesCount.Should().Be(2);
        stats.MemberEvents.Events.Should().HaveCount(3, "the events stay the members' history");
    }

    [Fact]
    public void ServiceMessages_CountInNoReplyFigureOfTheWhole()
    {
        // Arrange
        var users = new List<User> { new() { Id = "k1", FirstName = "Kira" }, new() { Id = "k2", FirstName = "Kai" } };
        var pin = TestMessages.Service("e1", Day0.AddMinutes(2));
        pin.ReplyToMessageId = "m1";
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "k1", Day0, "who is coming"),
            TestMessages.Text("m2", "k2", Day0.AddMinutes(1), "me", replyTo: "m1"),
            pin,
        };

        // Act
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Assert
        var replies = stats.WholeDialogStatistics.ReplyStatistics!;
        replies.TotalMessages.Should().Be(2);
        replies.TotalReplies.Should().Be(1, "a pin points at a message but answers nothing");
        replies.ReplyPercentage.Should().Be(50);
        replies.NonReplyMessagesCount.Should().Be(1);
    }

    [Fact]
    public void CrossUserModules_IncludeTheUnresolvedAuthor_AndDoNotThrow()
    {
        // Arrange & Act
        var stats = Build();

        // Assert
        stats.ConversationFlow.UsersResults.Should().HaveCount(4);
        stats.InitiativeStatistics.UsersResults.Should().HaveCount(4);
        stats.MonologueStatistics.UsersResults.Should().HaveCount(4);
        stats.DailyOpenerStatistics.UsersResults.Should().HaveCount(4);
        stats.Questions.UsersResults.Should().HaveCount(4);

        stats.Reciprocity.OverallSharePercentByUserId.Should().HaveCount(4);
        stats.Reciprocity.OverallSharePercentByUserId.Values.Sum().Should().BeApproximately(100, 0.001);
        stats.Reciprocity.OverallBalanceScore.Should().BeInRange(0, 1);
    }

    [Fact]
    public void MultipleUnresolvedAuthors_GetUniqueDisplayNames()
    {
        // The UI keys per-user dictionaries and chart series by FullName, so display names must be unique.

        // Arrange
        var users = new List<User> { new() { Id = "k1", FirstName = "Kira", LastName = "One" } };
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "k1", Day0.AddMinutes(0), "hello everyone here"),
            TestMessages.Text("m2", "ghost-a", Day0.AddMinutes(1), "the first ghost is talking"),
            TestMessages.Text("m3", "ghost-b", Day0.AddMinutes(2), "the second ghost is talking"),
        };

        // Act
        var stats = new DialogAnalysisResult("edge", "Edge group", messages, users,
            new StatisticsConfiguration(), DialogKind.Group);

        // Order follows first appearance: ghost-a keeps the base name, ghost-b is suffixed.

        // Assert
        stats.Users.Single(u => u.Id == "ghost-a").FullName.Should().Be(User.DeletedAccountName);
        stats.Users.Single(u => u.Id == "ghost-b").FullName.Should().Be($"{User.DeletedAccountName} 2");

        stats.UsersStatistics
            .Select(s => s.User)
            .OfType<User>()
            .Select(user => user.FullName)
            .Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void TwoNamedAuthorsOfOneName_GetUniqueDisplayNames()
    {
        // Arrange
        var users = new List<User>
        {
            new() { Id = "a1", FirstName = "Alex" },
            new() { Id = "a2", FirstName = "Alex" },
        };
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "a1", Day0.AddMinutes(0), "the first Alex is talking"),
            TestMessages.Text("m2", "a2", Day0.AddMinutes(1), "the second Alex is talking"),
        };

        // Act
        var stats = new DialogAnalysisResult("edge", "Edge group", messages, users,
            new StatisticsConfiguration(), DialogKind.Group);

        // Assert
        stats.Users.Single(u => u.Id == "a1").FullName.Should().Be("Alex");
        stats.Users.Single(u => u.Id == "a2").FullName.Should().Be("Alex 2");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALiteralNoNameName_IsNumbered_PastANamelessAuthorsShownName(bool namelessWritesFirst)
    {
        // A deleted account is shown "No name · 1001"; another member literally named so must not read the same.

        // Arrange
        var users = new List<User> { new() { Id = "1001" }, new() { Id = "1002", FirstName = "No name · 1001" } };
        var (first, second) = namelessWritesFirst ? ("1001", "1002") : ("1002", "1001");
        var messages = new List<Message>
        {
            TestMessages.Text("m1", first, Day0.AddMinutes(0), "the first one writes"),
            TestMessages.Text("m2", second, Day0.AddMinutes(1), "the second one writes"),
        };

        // Act
        var scopes = DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration()).UserScopes;

        // Assert
        var names = scopes.Select(scope => scope.User).OfType<User>().ToDictionary(user => user.Id, user => user.FullName);
        names["1001"].Should().Be("1001");
        names["1002"].Should().Be("No name · 1001 2");
    }

    [Fact]
    public void ParticipantWithNoTextMessages_DoesNotSinkTheAnalysis()
    {
        // A media-only member has a null MessagesPattern; its text-pattern dimensions must degrade to zero.

        // Arrange
        var users = new List<User>
        {
            new() { Id = "talker", FirstName = "Tess", LastName = "Talker" },
            new() { Id = "silent", FirstName = "Sam", LastName = "Silent" },
        };
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "talker", Day0.AddMinutes(0), "hello, this is some real text"),
            TestMessages.Text("m2", "talker", Day0.AddMinutes(1), "and a little more to chew on"),
            TestMessages.Text("m3", "silent", Day0.AddMinutes(2), string.Empty), // media-only: counts as a message, has no text
        };

        var stats = new DialogAnalysisResult("edge", "Edge group", messages, users,
            new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var silent = stats.UsersStatistics.Single(s => s.User?.Id == "silent");

        // Assert
        silent.StylometricFingerprint.Dimensions.Should().HaveCount(8);
        silent.StylometricFingerprint.Dimensions.Should().OnlyContain(d => !d.RawValue.HasValue || double.IsFinite(d.RawValue.Value));
    }
}
