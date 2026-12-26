using AntDesign;

using AwesomeAssertions;

using MultiMessengerAnalytics.Hosting.Localization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Localization;

public class TableSortTextsTests
{
    [Fact]
    public void Use_ChangesTheLocaleEveryTableOfTheInterfaceLanguageReads()
    {
        // Act
        TableSortTexts.Use();

        // Assert
        var table = LocaleProvider.GetLocale(InterfaceCulture.Name).Table;
        (table.TriggerAsc, table.TriggerDesc, table.CancelSort).Should().Be(
            ("Click to sort ascending", "Click to sort descending", "Click to clear sorting"));
    }
}
