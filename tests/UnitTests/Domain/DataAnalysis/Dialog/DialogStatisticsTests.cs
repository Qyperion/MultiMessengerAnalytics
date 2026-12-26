using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Dialog;

public class DialogStatisticsTests
{
    [Theory]
    [MemberData(nameof(MessagesDataGenerator.GetRandomMessages), MemberType = typeof(MessagesDataGenerator))]
    public void DialogStatistics_RandomMessages_ShouldCreateValidStatistics(IReadOnlyCollection<Message> messages)
    {
        // Arrange
        var users = MessagesBuilder.Authors();

        // Act
        var statistics = Analyses.PrivateChat(
            "test-dialog-id",
            "Test Dialog",
            messages,
            users);

        // Assert
        statistics.TargetDialogId.Should().Be("test-dialog-id");
        statistics.TargetDialogName.Should().Be("Test Dialog");
        statistics.Messages.Should().HaveCount(messages.Count);
        statistics.Users.Should().HaveCount(users.Count);
        statistics.LastMessageId.Should().Be(messages.MaxBy(m => m.Date)?.MessageId);

        statistics.UsersStatistics.Should().NotBeEmpty();
        var allStats = statistics.UsersStatistics.First();
        allStats.User.Should().BeNull();
        allStats.CountStatistics.MessagesCount.Should().Be(messages.Count);
    }

    [Fact]
    public void DialogStatistics_EmptyMessages_ShouldThrowException()
    {
        // Arrange
        var users = MessagesBuilder.Authors();
        var emptyMessages = Array.Empty<Message>();

        // Act
        var action = () => Analyses.PrivateChat(
            "test-dialog-id",
            "Test Dialog",
            emptyMessages,
            users);

        // Assert
        action.Should().Throw<InvalidOperationException>()
            .WithMessage("No messages");
    }

    [Fact]
    public void DialogStatistics_NullMessages_ShouldThrowArgumentNullException()
    {
        // Arrange
        var users = MessagesBuilder.Authors();

        // Act
        var action = () => Analyses.PrivateChat(
            "test-dialog-id",
            "Test Dialog",
            null!,
            users);

        // Assert
        action.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void DialogStatistics_NullUsers_ShouldThrowArgumentNullException()
    {
        // Arrange
        var messages = MessagesDataGenerator.GetRandomMessages().First()[0] as IReadOnlyCollection<Message>;

        // Act
        var action = () => Analyses.PrivateChat(
            "test-dialog-id",
            "Test Dialog",
            messages!,
            null!);

        // Assert
        action.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task Constructor_WithCorruptInput_DoesNotHang()
    {
        // Arrange — 1000 messages with sprinkled null MessageId, two reply cycles, shuffled (non-chronological) order.
        var users = new List<User>
        {
            new() { Id = "u1", FirstName = "Alice", LastName = "A" },
            new() { Id = "u2", FirstName = "Bob", LastName = "B" },
            new() { Id = "u3", FirstName = "Carol", LastName = "C" }
        };
        var baseDate = new DateTime(2024, 1, 1, 0, 0, 0);

        var corrupt = new List<Message>(1000);
        for (int i = 0; i < 1000; i++)
        {
            var messageId = i % 50 == 49 ? null : $"M{i}";
            var replyTo = i > 0 && i % 3 == 0 ? $"M{i - 1}" : string.Empty;

            corrupt.Add(new Message
            {
                MessageId = messageId!,
                FromId = users[i % users.Count].Id,
                Text = $"msg-{i}",
                Date = baseDate.AddSeconds(i * 7),
                ReplyToMessageId = replyTo
            });
        }

        corrupt.Add(new Message { MessageId = "CYC_A", FromId = "u1", Text = "a", Date = baseDate.AddHours(2), ReplyToMessageId = "CYC_B" });
        corrupt.Add(new Message { MessageId = "CYC_B", FromId = "u2", Text = "b", Date = baseDate.AddHours(2).AddSeconds(1), ReplyToMessageId = "CYC_A" });
        corrupt.Add(new Message { MessageId = "CYC_C", FromId = "u1", Text = "c", Date = baseDate.AddHours(3), ReplyToMessageId = "CYC_E" });
        corrupt.Add(new Message { MessageId = "CYC_D", FromId = "u2", Text = "d", Date = baseDate.AddHours(3).AddSeconds(1), ReplyToMessageId = "CYC_C" });
        corrupt.Add(new Message { MessageId = "CYC_E", FromId = "u3", Text = "e", Date = baseDate.AddHours(3).AddSeconds(2), ReplyToMessageId = "CYC_D" });

        var rng = new Random(42);
        var shuffled = corrupt.OrderBy(_ => rng.Next()).ToList();

        // Act
        var cancellationToken = TestContext.Current.CancellationToken;
        var buildTask = Task.Run(
            () => new DialogAnalysisResult(
                "corrupt-dialog", "Corrupt", shuffled, users,
                new StatisticsConfiguration(), DialogKind.Private, cancellationToken: cancellationToken),
            cancellationToken);
        var completed = await Task.WhenAny(buildTask, Task.Delay(TimeSpan.FromSeconds(5), cancellationToken));
        cancellationToken.ThrowIfCancellationRequested();

        // Assert
        completed.Should().BeSameAs(buildTask, "DialogStatistics must not hang on cycles or null MessageIds");
        var statistics = await buildTask;
        statistics.Should().NotBeNull();
        statistics.RapidFireMessaging.Should().NotBeNull();
    }

    [Fact]
    public void DialogStatistics_ShouldHaveUniqueId()
    {
        // Arrange
        var messages = MessagesBuilder.GenerateDialog(10).Build();
        var users = MessagesBuilder.Authors();

        // Act
        var statistics1 = Analyses.PrivateChat(
            "test-dialog-id",
            "Test Dialog",
            messages,
            users);
        var statistics2 = Analyses.PrivateChat(
            "test-dialog-id",
            "Test Dialog",
            messages,
            users);

        // Assert
        statistics1.Id.Should().NotBe(Guid.Empty);
        statistics2.Id.Should().NotBe(Guid.Empty);
        statistics1.Id.Should().NotBe(statistics2.Id);
    }
}
