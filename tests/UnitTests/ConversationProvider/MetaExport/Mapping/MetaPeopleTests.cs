using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.MetaExport.Mapping;

public class MetaPeopleTests
{
    private const string Owner = "Остап Тестовий";
    private const string Partner = "Pat Partner";

    [Fact]
    public void IdOf_AName_IsNineteenDigitsAndTheSameEveryTime()
    {
        // Act
        var id = MetaPeople.IdOf(Owner);

        // Assert
        id.Should().HaveLength(19).And.MatchRegex("^[0-9]+$");
        MetaPeople.IdOf(Owner).Should().Be(id);
        MetaPeople.IdOf(Partner).Should().NotBe(id);
    }

    // Sessions imported earlier hold these ids: made another way, a person would part from their messages.
    [Theory]
    [InlineData(Partner, "6174361555625819698")]
    [InlineData(Owner, "1227707500698223905")]
    public void IdOf_AName_IsTheIdImportedSessionsHold(string name, string id)
    {
        // Act
        var made = MetaPeople.IdOf(name);

        // Assert
        made.Should().Be(id);
    }
}
