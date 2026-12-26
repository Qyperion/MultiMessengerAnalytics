using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider;

public class FileImportGuideTests
{
    public static TheoryData<string> FileProviders => [.. Infos.Select(info => info.ProviderName)];

    private static readonly IReadOnlyList<IConversationProviderInfo> Infos =
        [new TelegramExportConversationProviderInfo(), new InstagramConversationProviderInfo(), new MessengerConversationProviderInfo(), new SignalConversationProviderInfo(),
            new WhatsAppConversationProviderInfo()];

    [Theory]
    [MemberData(nameof(FileProviders))]
    public void AProviderThatImportsAFile_SaysWhichFile_HowToMakeIt_AndWhatToDoAboutOneItTurnsDown(string providerName)
    {
        // Arrange
        var info = Infos.Single(candidate => candidate.ProviderName == providerName);

        // Act
        var guide = info.ImportGuide;

        // Assert
        info.ImportsFile.Should().BeTrue();
        guide.Should().NotBeNull();
        guide!.Extensions.Should().NotBeEmpty().And.OnlyContain(extension => extension.StartsWith('.') && guide.Accept.Contains(extension));
        new[] { guide.Steps.Count > 0, guide.Ways.Count > 0, guide.Places.Count > 0 }.Count(given => given).Should().Be(
            1, "a guide gives its steps as one list, by the place each part is made in, or by the place the one file is made in");
        guide.Ways.Should().OnlyContain(way => way.Steps.Count > 0 != way.Places.Count > 0);
        foreach (var places in guide.Ways.Select(way => way.Places).Append(guide.Places))
        {
            places.Should().OnlyContain(place => place.Steps.Count > 0);
            places.Count.Should().NotBe(1, "a switch needs something to switch to");
            places.Select(place => place.Title).Should().OnlyHaveUniqueItems("the switch tells the places apart by their titles");
        }

        guide.Ways.Select(way => way.Part).Should().OnlyHaveUniqueItems("an import names each of its files by its part");
        string[] sentences =
        [
            guide.Intro, guide.PickLabel, guide.WrongFileType, guide.UnknownContent, guide.MakeAgain, guide.NothingInAccount,
            guide.NothingInOneChat, .. guide.Steps, .. guide.Ways.SelectMany(way => way.Steps.Concat([way.Title, way.Intro, way.AddLabel, way.Absent])),
            .. guide.Ways.SelectMany(way => way.Places).Concat(guide.Places).SelectMany(place => place.Steps.Concat(place.Notes).Append(place.Title)),
            .. guide.Notes, .. guide.Asides,
            .. new[] { guide.OtherExportFormat, guide.UnreadableDates, guide.OtherLanguage, guide.OtherMessenger, guide.Repacked, guide.Unpacked }.OfType<string>(),
        ];
        sentences.Should().OnlyContain(sentence => !string.IsNullOrWhiteSpace(sentence));
        sentences.Should().OnlyContain(sentence => sentence.Split("**").Length % 2 == 1, "every bold mark is closed");
    }

    [Fact]
    public void GuideText_SetsTheWordsBetweenTheMarksInBold_AndKeepsEverySpaceAndComma()
    {
        // Act
        var parts = GuideText.PartsOf("In **Telegram Desktop** open **Settings**, then **Advanced**.");

        // Assert
        parts.Should().Equal(
            ("In ", false), ("Telegram Desktop", true), (" open ", false), ("Settings", true), (", then ", false), ("Advanced", true), (".", false));
        GuideText.PartsOf("**Bold** first").Should().Equal(("Bold", true), (" first", false));
        GuideText.PartsOf("No marks at all").Should().Equal(("No marks at all", false));
    }

    [Fact]
    public void AProviderThatSignsInToAnAccount_HasNoFileGuide()
    {
        // Act
        var info = new MultiMessengerAnalytics.ConversationProvider.Telegram.TelegramConversationProviderInfo();

        // Assert
        info.ImportsFile.Should().BeFalse();
        info.ImportGuide.Should().BeNull();
    }
}
