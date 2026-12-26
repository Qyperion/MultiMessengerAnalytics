using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class EmojiVarietyTests
{
    private const int MinUses = StatisticsConstants.EmojiVariety.MinUses;

    [Fact]
    public void NoEmoji_HasNoMeasures()
    {
        // Act
        var variety = EmojiVariety.Of(new Dictionary<string, int>());

        // Assert
        variety.Should().Be(new EmojiVariety(0, 0, null, null));
    }

    [Fact]
    public void BelowTheMinimumOfUses_KeepsTheCountsAndLeavesTheMeasuresOut()
    {
        // Act
        var variety = EmojiVariety.Of(Counts(MinUses - 10, 9));

        // Assert
        variety.Uses.Should().Be(MinUses - 1);
        variety.Distinct.Should().Be(2);
        variety.EffectiveNumber.Should().BeNull();
        variety.TopShare.Should().BeNull();
    }

    [Fact]
    public void EmojiUsedEquallyOften_HaveAnEffectiveNumberOfTheirCount()
    {
        // Arrange — six emoji, five uses each: exactly the minimum.
        var counts = Counts(5, 5, 5, 5, 5, 5);

        // Act
        var variety = EmojiVariety.Of(counts);

        // Assert
        variety.Uses.Should().Be(MinUses);
        variety.Distinct.Should().Be(6);
        variety.EffectiveNumber.Should().BeApproximately(6, 1e-9);
        variety.TopShare.Should().BeApproximately(5.0 / 6, 1e-9);
    }

    [Fact]
    public void OneFavoriteAmongMany_PullsTheEffectiveNumberTowardsOne()
    {
        // Arrange — ten emoji, one taking nine uses in ten.
        var counts = Counts(81, 1, 1, 1, 1, 1, 1, 1, 1, 1);

        // Act
        var variety = EmojiVariety.Of(counts);

        // Assert
        variety.Distinct.Should().Be(10);
        variety.EffectiveNumber.Should().BeInRange(1, 2);
        variety.TopShare.Should().BeApproximately(85.0 / 90, 1e-9);
    }

    [Fact]
    public void UserStatistics_CountTheEmojiOfEachPersonsOwnText()
    {
        // Arrange
        string grin = Emoji(0);
        string party = Emoji(1);
        var start = new DateTime(2024, 5, 1, 10, 0, 0);
        var messages = Enumerable.Range(0, MinUses)
            .Select(index => TestMessages.Text($"a{index}", "u1", start.AddMinutes(index), $"ок {(index % 2 == 0 ? grin : party)}"))
            .Append(TestMessages.Text("b", "u2", start.AddDays(1), $"да {grin}"))
            .ToList();

        // Act
        var users = Analyses.UsersStatistics(messages, TestUsers.AliceAndBob());

        // Assert
        var alice = users.Single(user => user.User?.Id == "u1").EmojiVariety;
        alice.Uses.Should().Be(MinUses);
        alice.EffectiveNumber.Should().BeApproximately(2, 1e-9);
        var bob = users.Single(user => user.User?.Id == "u2").EmojiVariety;
        bob.Should().Be(new EmojiVariety(1, 1, null, null));
        users.Single(user => user.User is null).EmojiVariety.Uses.Should().Be(MinUses + 1);
    }

    private static Dictionary<string, int> Counts(params int[] uses) =>
        uses.Select((count, index) => (Emoji: Emoji(index), count)).ToDictionary(entry => entry.Emoji, entry => entry.count);

    private static string Emoji(int index) => char.ConvertFromUtf32(0x1F600 + index);
}
