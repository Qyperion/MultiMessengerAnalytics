using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class StyleFingerprintTabTests
{
    private const string PlainLine = "Sure, see you at the station at noon.";

    [Fact]
    public void Insight_NamesTheOnlyParticipantWhoUsesADimension()
    {
        // Arrange
        var tab = PrivateTab(PlainLine, PlainLine + " 🙂");

        // Act
        var insight = tab.Insight;

        // Assert
        insight.Should().EndWith(
            "close on 7 of 8 dimensions. They differ most — compared with how much people usually differ — in emoji messages % " +
            "(only Bob uses it, 0% close).");
    }

    [Fact]
    public void Insight_GivesEachDifferentDimensionItsRatioAndCloseness()
    {
        // Arrange
        var tab = PrivateTab(PlainLine, "Sure, see you at the station at noon, and bring the long blue umbrella with you.");

        // Act
        var insight = tab.Insight;

        // Assert
        insight.Should().MatchRegex(@"They differ most — compared with how much people usually differ — in [a-z][^(]* \(\d+[.,]\d{2}×, \d+% close\) and [a-z][^(]* \(\d+[.,]\d{2}×, \d+% close\)\.$");
    }

    [Fact]
    public void Insight_OnEqualStyles_SaysTheyAreCloseOnEveryDimension()
    {
        // Arrange
        var tab = PrivateTab(PlainLine, PlainLine);

        // Act
        var insight = tab.Insight;

        // Assert
        insight.Should().StartWith("Ann and Bob write in a very similar style: ");
        insight.Should().EndWith("close on 8 of 8 dimensions. They are close on every dimension.");
    }

    [Fact]
    public void PrivateChat_BelowTheTextThreshold_ExplainsWhoWroteTooLittle()
    {
        // Arrange
        var (messages, users) = TextConversation.Build(150, 41);

        // Act
        var tab = new StyleTab(Analyses.PrivateChat("d", "Dialog", messages, users));

        // Assert
        tab.Pairs.Should().BeEmpty();
        tab.NoPairs.Should().Be("Too few text messages to compare styles: each side needs at least 100 (User2 wrote 41).");
    }

    [Fact]
    public void PrivateChat_ASideOfAFewTextMessages_IsLeftBlankOnEveryDimension_AndOffTheRadar()
    {
        // Arrange — User2 writes 7 text messages, under the floor of a share.
        var (messages, users) = TextConversation.Build(150, 7);

        // Act
        var tab = new StyleTab(Analyses.PrivateChat("d", "Dialog", messages, users));

        // Assert
        using var _ = new AssertionScope();
        tab.Dimensions.Should().OnlyContain(point => point.GetRaw("User2") == null && point.GetRaw("User1") != null);
        tab.RadarSeries.Select(user => user.Name).Should().Equal("User1");
        tab.BlankNote.Should().Be(
            $"A user with fewer than {StatisticsConstants.TextHabits.MinTextMessagesForShare} text messages is left blank.");
    }

    [Fact]
    public void Group_WithoutAMemberOfEnoughTextMessages_HasNoFingerprint()
    {
        // Arrange
        var (messages, users) = TextConversation.Build(40, 30, 7);

        // Act
        var tab = new StyleTab(new DialogAnalysisResult(
            "g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group));

        // Assert
        using var _ = new AssertionScope();
        tab.HasFingerprint.Should().BeFalse();
        tab.ParallelLines.Lines.Should().BeEmpty();
        StyleSimilarityWriter.NoFingerprintText.Should().Be(
            $"No one wrote {StatisticsConstants.TextHabits.MinTextMessagesForShare} text messages to fingerprint.");
    }

    [Fact]
    public void AllSidesOverTheFloor_LeaveNoBlankNote()
    {
        // Act
        var tab = PrivateTab(PlainLine, PlainLine);

        // Assert
        tab.BlankNote.Should().BeNull();
    }

    [Theory]
    [InlineData(99, true)]
    [InlineData(100, false)]
    public void Group_NotesMembersLeftOutOfThePairs_OnlyWhenSomeoneIsBelowTheThreshold(int thirdMemberTexts, bool expected)
    {
        // Arrange
        var (messages, users) = TextConversation.Build(150, 140, thirdMemberTexts);

        // Act
        var tab = new StyleTab(new DialogAnalysisResult(
            "g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group));

        // Assert
        tab.Pairs.Should().NotBeEmpty();
        tab.LeavesMembersOut.Should().Be(expected);
    }

    [Fact]
    public void Group_WithoutAnyPairAboveTheThreshold_NamesOnlyTheMostAMemberBelowItWrote()
    {
        // Arrange
        var (oneAbove, oneAboveUsers) = TextConversation.Build(150, 60, 30);
        var (noneAbove, noneAboveUsers) = TextConversation.Build(60, 30);

        // Act
        var one = new StyleTab(new DialogAnalysisResult(
            "g", "Group", oneAbove, oneAboveUsers, new StatisticsConfiguration(), DialogKind.Group));
        var none = new StyleTab(new DialogAnalysisResult(
            "g", "Group", noneAbove, noneAboveUsers, new StatisticsConfiguration(), DialogKind.Group));

        // Assert
        one.Pairs.Should().BeEmpty();
        one.NoPairs.Should().Be("Only User1 wrote 100 text messages (the next most: 60).");
        none.NoPairs.Should().Be("No member wrote 100 text messages (the most: 60).");
    }

    [Fact]
    public void Closeness_OfTwoUsers_IsTheDimensionScoreOfThePair()
    {
        // Arrange
        var tab = PrivateTab(PlainLine, PlainLine + " 🙂");
        var emoji = tab.Dimensions.Single(point => point.Dimension == StyleDimension.EmojiMessages);

        // Act & Assert
        tab.ShowsCloseness.Should().BeTrue();
        tab.Closeness(emoji).Should().Be(NumberFormat.Percent(0));
    }

    [Theory]
    [InlineData(150, 41)]
    [InlineData(150, 140, 120)]
    public void Closeness_IsHidden_BelowTheThresholdOrWithMoreThanTwoUsers(params int[] textMessagesPerUser)
    {
        // Arrange
        var (messages, users) = TextConversation.Build(textMessagesPerUser);
        var kind = textMessagesPerUser.Length == 2 ? DialogKind.Private : DialogKind.Group;

        // Act
        var tab = new StyleTab(new DialogAnalysisResult("d", "Dialog", messages, users, new StatisticsConfiguration(), kind));

        // Assert
        tab.ShowsCloseness.Should().BeFalse();
    }

    [Fact]
    public void Group_RadarDrawsEachMemberInTheirPageColor_InSeriesOrder()
    {
        // Arrange
        var (messages, users) = TextConversation.Build(150, 140, 120);

        // Act
        var tab = new StyleTab(new DialogAnalysisResult(
            "g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group));

        // Assert
        tab.Users.Select(user => user.Name).Should().Equal(tab.SeriesNames);
        tab.RadarColors.Should().Equal(tab.Users.Select(user => user.Color));
        tab.RadarColors.Should().Equal(UserColorsPalette.Series.Take(3));
    }

    [Fact]
    public void PrivateChat_RadarKeepsTheOwnerBlueAndThePartnerGreen()
    {
        // Arrange & Act
        var tab = PrivateTab(PlainLine, PlainLine);

        // Assert
        tab.RadarColors.Should().Equal(UserColorsPalette.Primary, UserColorsPalette.Secondary);
    }

    [Fact]
    public void Group_OfThreeMembers_OffersTheParallelViewFirst_WithALinePerMemberThroughEveryDimension()
    {
        // Arrange & Act
        var tab = GroupTab(PlainLine, PlainLine + " 🙂", "SURE!!! See you, then, at noon, ok?");

        // Assert
        tab.OffersParallel.Should().BeTrue();
        tab.View.Should().Be(StyleProfileView.Parallel);
        tab.ParallelLines.Axes.Select(axis => axis.Label).Should().Equal(tab.Dimensions.Select(point => point.DimensionLabel));
        tab.ParallelLines.Lines.Select(line => (line.Name, line.Color)).Should().Equal(tab.Users.Select(user => (user.Name, user.Color)));
        tab.ParallelLines.Lines.Should().OnlyContain(line => line.Values.Count == tab.Dimensions.Count);
    }

    [Fact]
    public void Group_ParallelLine_CarriesEachDimensionAsTheRawValuesTableWritesIt()
    {
        // Arrange & Act
        var tab = GroupTab(PlainLine, PlainLine, PlainLine);

        // Assert
        var line = tab.ParallelLines.Lines[0];
        var length = tab.Dimensions.Single(point => point.Dimension == StyleDimension.MeanMessageLength);
        var commas = tab.Dimensions.Single(point => point.Dimension == StyleDimension.Commas);
        line.ValueLines.Should().Contain($"{length.DimensionLabel}: {length.FormatRaw(length.GetRaw("Ann"))} chars");
        line.ValueLines.Should().Contain($"{commas.DimensionLabel}: {commas.FormatRaw(commas.GetRaw("Ann"))}");
    }

    [Fact]
    public void Group_ParallelView_KeepsTwoMembersOfOneNameAsTwoLines()
    {
        // Arrange & Act
        var tab = TabOf(DialogKind.Group, ["Ann", "Ann", "Cy"], PlainLine, PlainLine + " 🙂", PlainLine);

        // Assert
        tab.ParallelLines.Lines.Select(line => line.Name).Should().Equal(tab.SeriesNames).And.OnlyHaveUniqueItems();
        tab.ParallelLines.Lines[0].Values.Should().NotEqual(tab.ParallelLines.Lines[1].Values);
    }

    [Fact]
    public void PrivateChat_AndAGroupOfTwo_KeepTheRadarWithoutASwitch()
    {
        // Arrange & Act
        var privateTab = PrivateTab(PlainLine, PlainLine);
        var groupOfTwo = GroupTab(PlainLine, PlainLine);

        // Assert
        privateTab.OffersParallel.Should().BeFalse();
        groupOfTwo.OffersParallel.Should().BeFalse();
    }

    [Fact]
    public void Group_NamesEachMemberOnTheirOwnBar_InsteadOfALegend()
    {
        // Arrange & Act
        var tab = GroupTab(PlainLine, PlainLine, PlainLine);

        // Assert
        tab.ShowsLegend.Should().BeFalse();
        tab.Users.Select(tab.NameOnBar).Should().Equal(tab.SeriesNames);
    }

    [Fact]
    public void PrivateChat_KeepsItsLegend_AndLeavesTheBarsUnnamed()
    {
        // Arrange & Act
        var tab = PrivateTab(PlainLine, PlainLine);

        // Assert
        tab.ShowsLegend.Should().BeTrue();
        tab.Users.Select(tab.NameOnBar).Should().AllSatisfy(label => label.Should().BeNull());
    }

    [Theory]
    [InlineData("#a0d911", BarLabel.Dark)]
    [InlineData("#faad14", BarLabel.Dark)]
    [InlineData("#1890ff", BarLabel.Light)]
    [InlineData("#722ed1", BarLabel.Light)]
    public void BarLabel_IsDarkOnALightFill_AndWhiteOnADarkOne(string fill, string expected) =>
        BarLabel.ColorOn(fill).Should().Be(expected);

    [Fact]
    public void BarLabel_CutsANameLongerThanTheRankedBarAxisShows()
    {
        // Arrange
        var name = new string('a', BarLabel.NameMaxChars - 2) + " bcde";

        // Act
        var shown = BarLabel.Name(name);

        // Assert
        BarLabel.Name("Mara Member").Should().Be("Mara Member");
        shown.Should().Be(new string('a', BarLabel.NameMaxChars - 2) + "…");
    }

    [Fact]
    public void Group_ComparesADimensionByItsSpread_TheHighestValueOverTheLowest()
    {
        // Arrange
        var tab = GroupTab("Sure, see you at the station at noon, then.", "Sure, see you at noon.", "See you.");
        var length = tab.Dimensions.Single(point => point.Dimension == StyleDimension.MeanMessageLength);
        var values = tab.SeriesNames.Select(name => length.RawValueByUser[name]).ToList();

        // Act
        var spread = tab.Comparison(length);

        // Assert
        tab.ComparisonTitle.Should().Be("Spread");
        values.Max().Should().BeGreaterThan(values.Min());
        spread.Should().Be(NumberFormat.Times(values.Max() / values.Min()));
    }

    [Fact]
    public void Group_SpreadOfADimensionAMemberNeverUses_IsNotComparable()
    {
        // Arrange
        var tab = GroupTab("Sure, see you.", "Fine, see you.", "See you.");
        var commas = tab.Dimensions.Single(point => point.Dimension == StyleDimension.Commas);

        // Act & Assert
        tab.Comparison(commas).Should().Be("—");
    }

    [Fact]
    public void PrivateChat_ComparesADimensionByTheRatioOfTheTwo()
    {
        // Arrange
        var tab = PrivateTab(PlainLine, "See you.");
        var length = tab.Dimensions.Single(point => point.Dimension == StyleDimension.MeanMessageLength);

        // Act
        var ratio = tab.Comparison(length);

        // Assert
        tab.ComparisonTitle.Should().Be(ParticipantRatio.ColumnTitle);
        ratio.Should().Be(NumberFormat.Times(length.RawValueByUser[tab.SeriesNames[0]], length.RawValueByUser[tab.SeriesNames[1]]));
    }

    [Fact]
    public void PrivateChat_ADimensionNeitherSideUses_IsNotComparable_AsInThePairTables()
    {
        // Arrange
        var tab = PrivateTab(PlainLine, PlainLine);
        var emoji = tab.Dimensions.Single(point => point.Dimension == StyleDimension.EmojiMessages);

        // Act
        var ratio = tab.Comparison(emoji);

        // Assert
        emoji.GetRaw("Ann").Should().Be(0);
        emoji.GetRaw("Bob").Should().Be(0);
        ratio.Should().Be(Placeholder.Missing).And.Be(ParticipantRatio.Of(0, 0));
    }

    [Theory]
    [InlineData(PlainLine, PlainLine + " 🙂")]
    [InlineData(PlainLine + " 🙂", PlainLine)]
    public void PrivateChat_ADimensionOnlyOneSideUses_StillDivides(string annLine, string bobLine)
    {
        // Arrange
        var tab = PrivateTab(annLine, bobLine);
        var emoji = tab.Dimensions.Single(point => point.Dimension == StyleDimension.EmojiMessages);

        // Act
        var ratio = tab.Comparison(emoji);

        // Assert
        ratio.Should().Be(NumberFormat.Times(emoji.RawValueByUser["Ann"], emoji.RawValueByUser["Bob"])).And.NotBe(Placeholder.Missing);
    }

    [Fact]
    public void RawVocabularyRichness_HasTheThreeDecimalsOfOverview()
    {
        // Arrange
        var richness = new FingerprintRadarPoint { Dimension = StyleDimension.VocabularyRichness, DimensionLabel = "Vocabulary richness" };

        // Act
        var shown = richness.FormatRaw(0.16414);

        // Assert
        shown.Should().Be(NumberFormat.Decimal3(0.16414));
        richness.FormatRaw(null).Should().Be(Placeholder.Missing);
    }

    [Fact]
    public void ASideBelowOneWindowOfWords_HasNoVocabularyRichness_AndIsComparedOnTheOtherDimensions()
    {
        // Arrange — Ann writes 800 words, Bob 200.
        var tab = PrivateTab(PlainLine, "See you.");
        var richness = tab.Dimensions.Single(point => point.Dimension == StyleDimension.VocabularyRichness);

        // Act
        var pair = tab.Pairs.Single();

        // Assert
        richness.GetRaw("Ann").Should().NotBeNull();
        richness.GetRaw("Bob").Should().BeNull();
        richness.FormatRaw(richness.GetRaw("Bob")).Should().Be(Placeholder.Missing);
        tab.Comparison(richness).Should().Be(Placeholder.Missing);
        tab.Closeness(richness).Should().Be(Placeholder.Missing);
        pair.Similarity.DimensionScores.Should().HaveCount(tab.Dimensions.Count - 1);
        StyleSimilarityWriter.CloseDimensions(pair.Similarity).Should().EndWith($"of {tab.Dimensions.Count - 1}");
    }

    [Fact]
    public void Group_MemberBelowOneWindowOfWords_LeavesTheParallelLineWithoutThatAxis_AndTheSpreadToTheOthers()
    {
        // Arrange — Cy writes 200 words, the others 800 each.
        var tab = GroupTab(PlainLine, PlainLine + " 🙂", "See you.");
        var richness = tab.Dimensions.Single(point => point.Dimension == StyleDimension.VocabularyRichness);
        int axis = tab.Dimensions.ToList().IndexOf(richness);

        // Act
        var cy = tab.ParallelLines.Lines.Single(line => line.Name == "Cy");
        var ann = tab.ParallelLines.Lines.Single(line => line.Name == "Ann");

        // Assert
        cy.Values[axis].Should().BeNull();
        cy.ValueLines.Should().Contain($"{richness.DimensionLabel}: {Placeholder.Missing}");
        ann.Values[axis].Should().Be(richness.GetRaw("Ann"));
        tab.Comparison(richness).Should().Be(NumberFormat.Times(
            richness.RawValueByUser.Values.Max() / richness.RawValueByUser.Values.Min()));
    }

    [Fact]
    public void ASideWithoutText_ReadsADashOnEveryDimension_AndIsLeftOffTheRadar()
    {
        // Arrange — Ann writes, Bob sends only media.
        var tab = PrivateTab(PlainLine, string.Empty);

        // Act
        var dimensions = tab.Dimensions;

        // Assert
        dimensions.Should().OnlyContain(point => point.GetRaw("Bob") == null && point.GetRaw("Ann") != null);
        dimensions.Should().OnlyContain(point => point.FormatRaw(point.GetRaw("Bob")) == Placeholder.Missing);
        dimensions.Should().OnlyContain(point => tab.Comparison(point) == Placeholder.Missing);
        tab.RadarSeries.Select(user => user.Name).Should().Equal("Ann");
        tab.RadarColors.Should().Equal(UserColorsPalette.Primary);
    }

    [Fact]
    public void Group_MemberWithoutText_KeepsTheOthersInTheirOwnRadarColors()
    {
        // Arrange
        var tab = GroupTab(PlainLine, string.Empty, PlainLine + " 🙂");

        // Act
        var series = tab.RadarSeries;

        // Assert
        series.Select(user => user.Name).Should().Equal("Ann", "Cy");
        tab.RadarColors.Should().Equal(series.Select(user => user.Color));
        tab.Users.Single(user => user.Name == "Cy").Color.Should().Be(series[1].Color);
    }

    [Fact]
    public void PrivateChat_ASideWhoseTextHasNoLetter_IsNamedUnderTheRadar()
    {
        // Arrange — Bob writes text, but never a letter.
        var tab = PrivateTab(PlainLine, "👍 +1");
        var uppercase = tab.Dimensions.Single(point => point.Dimension == StyleDimension.Uppercase);

        // Act
        var note = tab.RadarGapsNote;

        // Assert
        uppercase.GetRaw("Bob").Should().BeNull();
        tab.RadarSeries.Select(user => user.Name).Should().Equal("Ann", "Bob");
        note.Should().Be("Bob writes no letter, so has no uppercase chars %: the radar can only draw that point at the center.");
    }

    [Fact]
    public void Group_MembersWhoseTextHasNoLetter_ShareOneSentence()
    {
        // Arrange
        var tab = GroupTab(PlainLine, "👍", "+1 !!!");

        // Act
        var note = tab.RadarGapsNote;

        // Assert
        note.Should().Be("Bob and Cy write no letter, so have no uppercase chars %: the radar can only draw those points at the center.");
    }

    [Theory]
    [InlineData(PlainLine)]
    [InlineData("")]
    public void Radar_WithAValueOnEveryAxis_OrASideItLeavesOff_HasNoNote(string bobLine)
    {
        // Arrange
        var tab = PrivateTab(PlainLine, bobLine);

        // Act & Assert
        tab.RadarGapsNote.Should().BeNull();
    }

    private static StyleTab PrivateTab(string annLine, string bobLine) => TabOf(DialogKind.Private, annLine, bobLine);

    private static StyleTab GroupTab(params string[] lines) => TabOf(DialogKind.Group, lines);

    private static StyleTab TabOf(DialogKind kind, params string[] lines) => TabOf(kind, ["Ann", "Bob", "Cy", "Dee"], lines);

    private static StyleTab TabOf(DialogKind kind, string[] names, params string[] lines)
    {
        var users = lines.Select((_, index) => new User { Id = UniqueId(names, index), FirstName = names[index] }).ToList();
        var messages = new List<Message>();
        var date = new DateTime(2024, 1, 1, 9, 0, 0);
        for (int round = 0; round < StatisticsConstants.Stylometry.MinTextMessagesPerSide; round++)
        {
            foreach (var (user, line) in users.Zip(lines))
            {
                messages.Add(new Message { MessageId = $"m{messages.Count + 1}", FromId = user.Id, Date = date, Text = line });
                date = date.AddMinutes(3);
            }
        }

        return new StyleTab(new DialogAnalysisResult(
            "d", "Dialog", messages, users, new StatisticsConfiguration(), kind));
    }

    [Fact]
    public void LimitedMembersNote_IsSaidOnlyWhereSomeoneIsLeftOut()
    {
        // Act & Assert
        new StyleTab(Analyses.Group(4)).LimitedNote.Should().BeNull();
        new StyleTab(Analyses.Group(14)).LimitedNote
            .Should().Be("Limited to the 10 most active members so the charts and table stay readable.");
    }

    private static string UniqueId(string[] names, int index)
    {
        string id = names[index].ToLowerInvariant();
        return names.Take(index).Contains(names[index]) ? $"{id}{index}" : id;
    }

    private sealed class StyleTab : StyleFingerprintTabComponent
    {
        public StyleTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public string Insight => SimilarityInsight;
        public IReadOnlyList<SimilarityRow> Pairs => Fingerprints.SimilarityRows;
        public string NoPairs => NoPairsDescription;
        public string? LimitedNote => LimitedMembersNote;
        public bool LeavesMembersOut => LeavesMembersOutOfPairs;
        public IReadOnlyList<FingerprintRadarPoint> Dimensions => Fingerprints.Points;
        public bool ShowsCloseness => Fingerprints.HasCloseness;
        public string Closeness(FingerprintRadarPoint point) => Fingerprints.FormatCloseness(point);
        public IReadOnlyList<FingerprintUser> Users => Fingerprints.Users;
        public bool ShowsLegend => !ShowsNamesOnBars;
        public string? NameOnBar(FingerprintUser user) => BarLabelOf(user);
        public IReadOnlyList<string> SeriesNames => Fingerprints.UserNames;
        public IReadOnlyList<string> RadarColors => EmphasisRadarOptions.Colors;
        public IReadOnlyList<FingerprintUser> RadarSeries => EmphasisRadarUsers;
        public string? RadarGapsNote => EmphasisRadarGapsNote;
        public string ComparisonTitle => Fingerprints.ComparisonTitle;
        public string Comparison(FingerprintRadarPoint point) => Fingerprints.FormatComparison(point);
        public bool OffersParallel => OffersParallelView;
        public string? BlankNote => BlankMembersNote;
        public bool HasFingerprint => Fingerprints.HasData;
        public StyleProfileView View => ProfileView;
        public StyleParallels ParallelLines => Parallels;
    }
}
