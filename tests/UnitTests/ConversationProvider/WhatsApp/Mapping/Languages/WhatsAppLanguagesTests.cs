using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using System.Reflection;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping.Languages;

public partial class WhatsAppLanguagesTests
{
    private static readonly PropertyInfo[] Keys = [.. typeof(WhatsAppLanguage).GetProperties().Where(property => property.PropertyType == typeof(SourceWords))];

    private static readonly IReadOnlySet<string> NoAuthors = new HashSet<string>();

    public static TheoryData<string> Languages => [.. WhatsAppLanguages.All.Select(language => language.Code)];

    [Theory]
    [MemberData(nameof(Languages))]
    public void Language_SaysForEveryThingWhatEachSourceWrites_OrThatItIsNotKnown(string code)
    {
        // Arrange
        var language = WhatsAppLanguages.All.Single(candidate => candidate.Code == code);

        // Act
        var missing = Keys
            .SelectMany(key => Enum.GetValues<WhatsAppSource>().Select(source => (Key: key.Name, Source: source, Words: (key.GetValue(language) as SourceWords)?[source])))
            .Where(entry => entry.Words is null)
            .Select(entry => $"{entry.Key} of {entry.Source}");

        // Assert
        Keys.Should().NotBeEmpty();
        missing.Should().BeEmpty();
    }

    [Fact]
    public void Templates_HoldOnlyTheTokensOfANameAMakerATitleAKindAndTheRest()
    {
        // Act
        var badTokens = WhatsAppLanguages.All
            .SelectMany(language => Keys.SelectMany(key => ((SourceWords)key.GetValue(language)!).All))
            .SelectMany(words => Token().Matches(words).Select(match => match.Value))
            .Where(token => token is not ("{name}" or "{by}" or "{title}" or "{kind}" or "{rest}"));

        // Assert
        badTokens.Should().BeEmpty();
    }

    [Fact]
    public void Codes_AreOneALanguage()
    {
        // Assert
        WhatsAppLanguages.All.Select(language => language.Code).Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData("Ви створили цю групу", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Додано Daria", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Ви створює групу", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Alex додає Daria", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Daria вийшли", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Alex змінює значок групи", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Alex очищує опис групи", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Alex створив(-ла) групу «Hike»", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Alex added Daria", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Alex created the group “Hike.”", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Daria left", WhatsAppServiceKind.GroupEvent)]
    [InlineData("~\u202FDaria joined using a group link.", WhatsAppServiceKind.GroupEvent)]
    [InlineData("You changed the group name to 'Hike'", WhatsAppServiceKind.GroupEvent)]
    [InlineData("You were added", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Daria, +380 67 555 0142 and 2 others left", WhatsAppServiceKind.GroupEvent)]
    [InlineData("You added Daria, Ostap, and 2 others. Tap to see all.", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Daria joined using your invite", WhatsAppServiceKind.GroupEvent)]
    [InlineData("You joined using this group's invite link", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Alex removed Daria", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Alex made Daria an admin", WhatsAppServiceKind.GroupEvent)]
    [InlineData("You're now an admin", WhatsAppServiceKind.GroupEvent)]
    [InlineData("Повідомлення, надіслані собі, захищено наскрізним шифруванням. Ніхто інший не може їх прочитати. *Докладніше*", WhatsAppServiceKind.ChatWithSelf)]
    [InlineData("Messages to yourself are end-to-end encrypted. No one else can read them. *Learn more*", WhatsAppServiceKind.ChatWithSelf)]
    [InlineData("Повідомлення та дзвінки захищено наскрізним шифруванням. *Докладніше*", WhatsAppServiceKind.Other)]
    [InlineData("Сообщения и звонки защищены сквозным шифрованием. Третьи лица, включая WhatsApp, не\u00A0могут прочитать ваши сообщения или прослушать звонки.", WhatsAppServiceKind.Other)]
    [InlineData("Your security code with Daria changed. Tap to learn more.", WhatsAppServiceKind.Other)]
    [InlineData("Код безпеки Daria змінився. Торкніться, щоб дізнатися більше.", WhatsAppServiceKind.Other)]
    [InlineData("You pinned a message", WhatsAppServiceKind.Other)]
    public void LineOfTheService_IsKnown_WithItsKind(string line, WhatsAppServiceKind kind)
    {
        // Assert
        WhatsAppLanguages.IsServiceLine(line).Should().BeTrue();
        WhatsAppLanguages.ServiceKindOf(line).Should().Be(kind);
    }

    public static TheoryData<string, DtoMembershipEventType, string?, string[], bool, string?> MembershipLines => new()
    {
        { "Alex added Daria", DtoMembershipEventType.Joined, "Alex", ["Daria"], false, null },
        { "Alex added you", DtoMembershipEventType.Joined, "Alex", [], true, null },
        { "Alex added you.", DtoMembershipEventType.Joined, "Alex", [], true, null },
        { "You added Daria and Ostap", DtoMembershipEventType.Joined, "You", ["Daria", "Ostap"], false, null },
        { "You added Daria, Ostap, and 2 others. Tap to see all.", DtoMembershipEventType.Joined, "You", ["Daria", "Ostap"], false, null },
        { "Alex added Daria. Tap to change who can add other members.", DtoMembershipEventType.Joined, "Alex", ["Daria"], false, null },
        { "Daria, +380 67 555 0142 and +380 67 555 0143 were added", DtoMembershipEventType.Joined, null, ["Daria", "+380 67 555 0142", "+380 67 555 0143"], false, null },
        { "Daria was added", DtoMembershipEventType.Joined, null, ["Daria"], false, null },
        { "Додано Daria", DtoMembershipEventType.Joined, null, ["Daria"], false, null },
        { "Alex додає Daria, Ostap та Petro", DtoMembershipEventType.Joined, "Alex", ["Daria", "Ostap", "Petro"], false, null },
        { "Daria та Ostap приєдналися за посиланням", DtoMembershipEventType.Joined, null, ["Daria", "Ostap"], false, null },
        { "Alex додав(-ла) вас", DtoMembershipEventType.Joined, "Alex", [], true, null },
        { "Alex вилучає Daria", DtoMembershipEventType.Left, "Alex", ["Daria"], false, null },
        { "Daria вийшли", DtoMembershipEventType.Left, null, ["Daria"], false, null },
        { "Alex змінює назву групи на «Hike»", DtoMembershipEventType.TitleChanged, "Alex", [], false, "Hike" },
        { "Daria joined using this group's invite link", DtoMembershipEventType.Joined, null, ["Daria"], false, null },
        { "Daria and Ostap joined via invite link", DtoMembershipEventType.Joined, null, ["Daria", "Ostap"], false, null },
        { "~ Daria joined using a group link.", DtoMembershipEventType.Joined, null, ["~ Daria"], false, null },
        { "Alex removed Daria", DtoMembershipEventType.Left, "Alex", ["Daria"], false, null },
        { "Daria left", DtoMembershipEventType.Left, null, ["Daria"], false, null },
        { "Daria, Ostap and 2 others left", DtoMembershipEventType.Left, null, ["Daria", "Ostap"], false, null },
        { "Alex changed the group name to 'Hike'", DtoMembershipEventType.TitleChanged, "Alex", [], false, "Hike" },
        { "You changed the subject from \"Walk\" to \"Hike\"", DtoMembershipEventType.TitleChanged, "You", [], false, "Hike" },
    };

    [Theory]
    [MemberData(nameof(MembershipLines))]
    public void MembershipOf_ALineOfAGroupsMembersOrTitle_NamesWhoMadeItAndWhom(
        string line, DtoMembershipEventType type, string? by, string[] members, bool isOfTheOwner, string? newTitle)
    {
        // Act
        var membership = WhatsAppLanguages.MembershipOf(line, NoAuthors);

        // Assert
        membership.Should().BeEquivalentTo(new { Type = type, By = by, Members = members, IsOfTheOwner = isOfTheOwner, NewTitle = newTitle });
    }

    [Theory]
    [InlineData("Іван, сантехнік вийшли", "Іван, сантехнік")]
    [InlineData("Mom and Dad left", "Mom and Dad")]
    [InlineData("Alex added Daria, Mom and Dad, Іван, сантехнік and 2 others", "Daria", "Mom and Dad", "Іван, сантехнік")]
    [InlineData("Alex added Mom, Dad and Daria", "Mom", "Dad", "Daria")]
    public void MembershipOf_AnAuthorWhoseNameHoldsACommaOrAnAnd_IsNamedWhole(string line, params string[] members)
    {
        // Act
        var membership = WhatsAppLanguages.MembershipOf(line, new HashSet<string> { "Alex", "Mom and Dad", "Іван, сантехнік" });

        // Assert
        membership!.Members.Should().Equal(members);
    }

    [Theory]
    [InlineData("Alex removed Daria as admin")]
    [InlineData("Alex made Daria an admin")]
    [InlineData("You're now an admin")]
    [InlineData("Alex призначає Daria адміністраторами")]
    [InlineData("Alex позбавляє Daria прав адміністратора")]
    [InlineData("Тепер ви адміністратор")]
    [InlineData("You created group \"Hike\"")]
    [InlineData("Alex created the group “Hike.”")]
    public void MembershipOf_ALineOfAGroupThatChangesNoMember_IsNone(string line)
    {
        // Assert
        WhatsAppLanguages.MembershipOf(line, NoAuthors).Should().BeNull();
    }

    [Theory]
    [InlineData("Taras: I added sugar")]
    [InlineData("Taras: Daria left")]
    [InlineData("Taras: Daria вийшли")]
    [InlineData("Taras: hi")]
    public void MessageSomeoneWrote_IsNoLineOfTheService(string line)
    {
        // Assert
        WhatsAppLanguages.IsServiceLine(line).Should().BeFalse();
    }

    [GeneratedRegex(@"\{[^{}]*\}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Token();
}
