using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;
using System.Text.Json;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text.WritingAnalysis;

public class LanguageStatisticsTests
{
    [Fact]
    public void EmptyMessages_ReturnsNoDetectedLanguages()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new LanguageStatistics(messages);

        // Assert
        statistics.DetectedLanguages.Should().BeEmpty();
    }

    [Fact]
    public void ForwardedMessagesAndEmptyText_AreIgnored()
    {
        // Arrange
        var messages = new[]
        {
            TestMessages.Unattributed(LongEnglishText(), isForwarded: true),
            TestMessages.Unattributed(string.Empty),
            TestMessages.Unattributed(null)
        };

        // Act
        var statistics = new LanguageStatistics(messages);

        // Assert
        statistics.DetectedLanguages.Should().BeEmpty();
    }

    [Fact]
    public void OnlyForwardedMessagesAfterFiltering_ReturnsNoDetectedLanguages()
    {
        // Arrange
        var messages = new[]
        {
            TestMessages.Unattributed(LongEnglishText(), isForwarded: true),
            TestMessages.Unattributed(LongEnglishText(), isForwarded: true)
        };

        // Act
        var statistics = new LanguageStatistics(messages);

        // Assert
        statistics.DetectedLanguages.Should().BeEmpty();
    }

    [Fact]
    public void LongEnglishText_DetectsFractionsWithinUnitRange()
    {
        // Arrange
        var messages = new[] { TestMessages.Unattributed(LongEnglishText()) };

        // Act
        var statistics = new LanguageStatistics(messages);

        // Assert
        statistics.DetectedLanguages.Should().NotBeEmpty();
        statistics.DetectedLanguages.Should().OnlyContain(language => language.Fraction >= 0 && language.Fraction <= 1);
        statistics.DetectedLanguages.Sum(language => language.Fraction).Should().BeApproximately(1, 0.0001);
    }

    [Fact]
    public void EnumerableConstructor_Empty_LeavesDetectedLanguagesEmpty()
    {
        // Arrange — variable typed as IEnumerable<Message> picks the dedicated overload.
        IEnumerable<Message> messages = [];

        // Act
        var statistics = new LanguageStatistics(messages);

        // Assert
        statistics.DetectedLanguages.Should().BeEmpty();
    }

    [Fact]
    public void EnumerableConstructor_OnlyForwardedOrEmptyText_FiltersToZeroAndReturnsEmpty()
    {
        // Arrange
        IEnumerable<Message> messages = new[]
        {
            TestMessages.Unattributed(LongEnglishText(), isForwarded: true),
            TestMessages.Unattributed(string.Empty),
            TestMessages.Unattributed(null),
        }.AsEnumerable();

        // Act
        var statistics = new LanguageStatistics(messages);

        // Assert
        statistics.DetectedLanguages.Should().BeEmpty();
    }

    [Fact]
    public void EnumerableConstructor_LongEnglishText_DetectsAtLeastOneLanguage()
    {
        // Arrange
        IEnumerable<Message> messages = new[] { TestMessages.Unattributed(LongEnglishText()) }.AsEnumerable();

        // Act
        var statistics = new LanguageStatistics(messages);

        // Assert
        statistics.DetectedLanguages.Should().NotBeEmpty();
        statistics.DetectedLanguages.Sum(language => language.Fraction).Should().BeApproximately(1, 0.0001);
    }

    [Theory]
    [MemberData(nameof(SampleLanguages))]
    public void ChatInOneLanguage_IsAlmostAllThatLanguage(string language)
    {
        // Arrange
        var messages = Chat(Samples[language], repeats: 3);

        // Act
        var statistics = new LanguageStatistics(messages);

        // Assert
        statistics.DetectedLanguages[0].Language.Should().Be(EnglishName(language));
        statistics.DetectedLanguages[0].Fraction.Should().BeGreaterThan(0.95);
    }

    [Theory]
    [InlineData("uk", "en")]
    [InlineData("ru", "en")]
    public void RepliesInAnotherScript_KeepAtLeastHalfTheirShareOfTheText(string language, string replies)
    {
        // Arrange — every third line is a reply, so every chunk mixes both, and CLD3 measures a mixed chunk in UTF-8
        // bytes, where a Cyrillic letter weighs two Latin ones.
        var lines = Samples[language].Zip(Samples[replies], (line, reply) => new[] { line, line, reply })
            .SelectMany(triple => triple)
            .ToArray();

        // Act
        var statistics = new LanguageStatistics(Chat(lines, repeats: 3));

        // Assert
        statistics.DetectedLanguages.Take(2).Select(detected => detected.Language)
            .Should().Equal(EnglishName(language), EnglishName(replies));
        statistics.DetectedLanguages[1].Fraction.Should().BeGreaterThan(ShareOf(lines, replies) / 2);
    }

    [Theory]
    [InlineData("uk", "ru")]
    [InlineData("uk", "en")]
    public void StretchesInTwoLanguages_EachKeepTheirShareOfTheText(string first, string second)
    {
        // Arrange — stretches of fifteen lines of each language in turn.
        var lines = Samples[first].Chunk(15).Zip(Samples[second].Chunk(15), (stretch, next) => stretch.Concat(next))
            .SelectMany(stretches => stretches)
            .ToArray();

        // Act
        var statistics = new LanguageStatistics(Chat(lines, repeats: 1));

        // Assert
        statistics.DetectedLanguages.Take(2).Select(detected => detected.Language)
            .Should().BeEquivalentTo([EnglishName(first), EnglishName(second)]);
        statistics.DetectedLanguages.Single(detected => detected.Language == EnglishName(second)).Fraction
            .Should().BeApproximately(ShareOf(lines, second), 0.15);
    }

    [Fact]
    public void LinksCarryNoLanguage()
    {
        // Arrange
        var messages = new[]
        {
            TestMessages.Unattributed("https://youtu.be/dQw4w9WgXcQ"),
            TestMessages.Unattributed("https://www.instagram.com/p/C8x3kLmN2pQ/"),
            TestMessages.Unattributed("https://docs.google.com/spreadsheets/d/1aBcD/edit"),
        };

        // Act
        var statistics = new LanguageStatistics(messages);

        // Assert
        statistics.DetectedLanguages.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(SampleLanguages))]
    public void LinksAmongLines_ChangeNothing(string language)
    {
        // Arrange
        var lines = Samples[language]
            .SelectMany((line, index) => index % 5 == 0 ? [line, "https://youtu.be/dQw4w9WgXcQ"] : new[] { line })
            .ToArray();

        // Act
        var statistics = new LanguageStatistics(Chat(lines, repeats: 2));

        // Assert
        statistics.DetectedLanguages.Should().Equal(new LanguageStatistics(Chat(Samples[language], repeats: 2)).DetectedLanguages);
    }

    [Theory]
    [InlineData("Завтра ујутру идемо на пијацу, па ћемо после ручка сви заједно да се нађемо код куће и попијемо кафу.", "Serbian")]
    [InlineData("मैं कल सुबह बाज़ार जाऊँगा और फिर दोपहर के खाने के बाद हम सब घर पर मिलेंगे और चाय पिएँगे।", "Hindi")]
    [InlineData("我们明天早上去市场买菜，然后午饭后大家一起在家里见面喝茶，晚上再去看电影。", "Chinese")]
    [InlineData("מחר בבוקר נלך לשוק ואחרי ארוחת הצהריים ניפגש כולנו בבית ונשתה קפה ביחד עם כל המשפחה.", "Hebrew")]
    public void ALanguageIsNamedByItsOwnCode_NotByACultureOfItsScript(string text, string expected)
    {
        // Act
        var statistics = new LanguageStatistics(Chat([text], repeats: 3));

        // Assert
        statistics.DetectedLanguages[0].Language.Should().Be(expected);
    }

    [Theory]
    [InlineData("ru-Latn", "Russian (Latin)")]
    [InlineData("ht", "Haitian Creole")]
    [InlineData("xx", "xx")]
    [InlineData("qqq", "qqq")]
    public void NameOf_ALanguageDotNetHasNoCultureFor_IsStillToldApart(string code, string expected) =>
        LanguageStatistics.NameOf(code).Should().Be(expected);

    // The same chat lines in each language, keyed by ISO 639-1 code, so shares of a mixed chat compare like for like.
    private static readonly Dictionary<string, string[]> Samples = LoadSamples();

    public static TheoryData<string> SampleLanguages => [.. Samples.Keys];

    private static Dictionary<string, string[]> LoadSamples() =>
        JsonSerializer.Deserialize<Dictionary<string, string[]>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Domain", "DataAnalysis", "Modules", "Text", "WritingAnalysis", "LanguageSamples.json")))
        ?? throw new InvalidOperationException("LanguageSamples.json holds no samples.");

    private static string EnglishName(string language) => CultureInfo.GetCultureInfo(language).EnglishName;

    private static Message[] Chat(string[] lines, int repeats) =>
        Enumerable.Repeat(lines, repeats).SelectMany(round => round).Select(line => TestMessages.Unattributed(line)).ToArray();

    private static double ShareOf(string[] lines, string language) =>
        (double)lines.Where(Samples[language].Contains).Sum(line => line.Length) / lines.Sum(line => line.Length);

    private static string LongEnglishText()
    {
        return "This is a deliberately long and simple English paragraph used only for a deterministic smoke test. " +
            "It contains enough words for the language detector to return a stable prediction without relying on a short mixed-language string.";
    }
}
