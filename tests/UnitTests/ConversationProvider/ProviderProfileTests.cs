using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider;

public class ProviderProfileTests
{
    [Theory]
    [InlineData(ProviderData.ExactEdits)]
    [InlineData(ProviderData.ForwardDates)]
    [InlineData(ProviderData.ExactEdits | ProviderData.Forwards | ProviderData.ForwardDates)]
    [InlineData(ProviderData.RosterJoins)]
    [InlineData(ProviderData.CallKinds)]
    [InlineData(ProviderData.DeclinedCalls)]
    [InlineData(ProviderData.CallDurations | ProviderData.Roster | ProviderData.RosterJoins)]
    public void ARefinement_CannotBeListedWithoutTheDataItRefines(ProviderData data)
    {
        // Act
        var act = () => new ProviderProfile("A source", ProviderCapabilities.None, data, ProviderMediaTypes.Attachments, ConversationKinds.Private);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ARefinement_IsListedTogetherWithItsBase()
    {
        // Act
        var profile = new ProviderProfile(
            "A source",
            ProviderCapabilities.Photos,
            ProviderData.Edits | ProviderData.EditDates | ProviderData.ExactEdits | ProviderData.Forwards | ProviderData.ForwardDates,
            ProviderMediaTypes.Attachments,
            ConversationKinds.Private);

        // Assert
        profile.SourceName.Should().Be("A source");
        profile.OwnNotes.Should().BeEmpty();
        profile.Capabilities.Should().Be(ProviderCapabilities.Photos);
        profile.Data.Should().HaveFlag(ProviderData.ExactEdits).And.HaveFlag(ProviderData.ForwardDates);
    }

    [Fact]
    public void AChat_TellsWhatItLists_NeverBeyondItsProvider()
    {
        // Arrange
        var profile = new ProviderProfile(
            "A source", ProviderCapabilities.None, ProviderData.Seconds | ProviderData.Edits, ProviderMediaTypes.Attachments, ConversationKinds.Private);

        // Act & Assert
        profile.DataOf(ProviderData.Seconds).Should().Be(ProviderData.Seconds);
        profile.DataOf(ProviderData.Seconds | ProviderData.Reactions).Should().Be(ProviderData.Seconds);
        profile.DataOf(ProviderData.None).Should().Be(ProviderData.None);
    }

    [Fact]
    public void AChatThatListsNothing_TellsAllItsProviderDoes()
    {
        // Arrange
        var profile = new ProviderProfile(
            "A source", ProviderCapabilities.None, ProviderData.Seconds | ProviderData.Edits, ProviderMediaTypes.Attachments, ConversationKinds.Private);

        // Act & Assert
        profile.DataOf(chatData: null).Should().Be(ProviderData.Seconds | ProviderData.Edits);
    }

    [Fact]
    public void EveryRefinementAndBase_IsAKindOfTheCatalog()
    {
        // Act & Assert
        ProviderProfile.Refinements.Keys.Concat(ProviderProfile.Refinements.Values)
            .Should().OnlyContain(kind => Enum.IsDefined(kind) && kind != ProviderData.None);
    }

    [Fact]
    public void TheCatalogs_GiveEachKindItsOwnBit()
    {
        // Act
        var data = Enum.GetValues<ProviderData>().Where(kind => kind != ProviderData.None).Select(kind => (int)kind);
        var capabilities = Enum.GetValues<ProviderCapabilities>()
            .Where(capability => capability != ProviderCapabilities.None).Select(capability => (int)capability);

        // Assert
        data.Should().OnlyContain(bits => int.IsPow2(bits)).And.OnlyHaveUniqueItems();
        capabilities.Should().OnlyContain(bits => int.IsPow2(bits)).And.OnlyHaveUniqueItems();
    }
}
