using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider;

public class ProviderDataEvidenceTests
{
    [Fact]
    public void EveryKindOfData_IsCheckedAgainstWhatAProviderReturns_OrSaidToShowNowhere()
    {
        // Arrange
        var kinds = Enum.GetValues<ProviderData>().Where(kind => kind != ProviderData.None);

        // Act
        IEnumerable<ProviderData> covered =
            [.. ProviderDataEvidence.InMessage.Keys, .. ProviderDataEvidence.InSomeMessages.Keys, ProviderData.Roster, ProviderData.RosterJoins, ProviderData.PeopleContacts,
             .. ProviderDataEvidence.ShownByNothing];

        // Assert
        covered.Should().BeEquivalentTo(kinds, "a new kind needs the field it shows in, so a provider cannot list it idly");
    }
}
