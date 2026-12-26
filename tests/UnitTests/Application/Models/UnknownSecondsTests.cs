using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped.WrappedYearFixtures;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class UnknownSecondsTests
{
    private static readonly ProviderData AllButSeconds = ProviderSets.AllData & ~ProviderData.Seconds;

    private static DialogAnalysisResult Dialog()
    {
        var (messages, users) = CharacterizationDialog.Build();
        return new DialogAnalysisResult("d", "Dialog", messages, users, new StatisticsConfiguration(), DialogKind.Private);
    }

    [Fact]
    public void Sessions_ReadInWholeMinutes_AndSayWhy()
    {
        // Act
        var told = new SessionsProbe(Dialog().ToldOnly(ProviderSets.AllData));
        var untold = new SessionsProbe(Dialog().ToldOnly(AllButSeconds));

        // Assert
        told.Note.Should().BeNull();
        told.Durations.Should().Contain(text => text.EndsWith('s'), "the dialog has sessions of seconds");
        untold.Note.Should().Be(ProviderSets.NoteFor(ProviderData.Seconds));
        untold.Durations.Should().OnlyContain(text => text == DurationFormatExtensions.UnderAMinute || !text.EndsWith('s'));
    }

    [Theory]
    [InlineData(30, 30, "You both answer within a minute")]
    [InlineData(60, 90, "You both answer in about a minute")]
    [InlineData(150, 61, "Bob answers in about a minute")]
    public void RepliesFaster_WithTimesToTheMinute_ComparesWholeMinutes(int ownerSeconds, int partnerSeconds, string headline)
    {
        // Arrange
        var year = Private(100) with
        {
            TimesToTheSecond = false,
            Owner = Me with { ConversationalReplies = 40, ConversationalReplyMedian = TimeSpan.FromSeconds(ownerSeconds) },
            Partner = Bob with { ConversationalReplies = 40, ConversationalReplyMedian = TimeSpan.FromSeconds(partnerSeconds) },
        };

        // Act
        var slide = SlideOf(year, WrappedSlideKind.RepliesFaster);

        // Assert
        slide.Headline.ToString().Should().Be(headline);
        slide.Lead!.ToString().Should().NotContain("s for");
    }

    [Fact]
    public void TheGlossary_LeavesRapidFireOut_WithoutSeconds()
    {
        // Act
        var names = GlossaryView.Build(GlossaryScope.All, search: null, MetricHelpContext.Of(new StatisticsSettings()),
                tells: kind => AllButSeconds.HasFlag(kind))
            .SelectMany(section => section.Rows).Select(row => row.Entry.Name);

        // Assert
        names.Should().NotContain("Rapid-fire messages");
    }

    private sealed class SessionsProbe : SessionStatisticsTabComponent
    {
        public SessionsProbe(DialogAnalysisResult statistics)
        {
            Statistics = statistics;
            AppState = ProviderAppState.Telling(ProviderData.None);
        }

        public string? Note => SecondsNote;

        public IEnumerable<string> Durations =>
            [.. LongestSessionsViewModels.Select(row => row.DurationText), FormatGap(SessionStatistics.MedianSessionDuration)];
    }
}
