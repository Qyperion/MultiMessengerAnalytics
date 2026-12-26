using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Corpus;

public class ExportOwnerSwapTests
{
    private static readonly DateTime Date = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ApplyTo_TheTraceOfAMessageTakenBack_NamesTheUserTheOwnerIsMadeInto()
    {
        // Arrange
        var swap = new ExportOwnerSwap("7", new DtoUser { Id = "9", FirstName = "Ostap" });
        var trace = ExportMessages.Unsent("12", Date, "7");

        // Act
        var kept = swap.ApplyTo(trace);

        // Assert
        kept.Should().BeTrue();
        trace.ServiceEvent!.ActorUserId.Should().Be("9");
    }

    [Fact]
    public void ApplyTo_TheTraceOfAMessageOfTheOwnerTakenOut_StaysAndNamesNoOne()
    {
        // Arrange
        var swap = ExportOwnerSwap.OfPlaceholder(owner: null);
        var trace = ExportMessages.Unsent("12", Date, ExportOwnerPlaceholder.UserId);
        var namesThePlaceholder = ExportOwnerPlaceholder.IsNamedIn(trace);

        // Act
        var kept = swap.ApplyTo(trace);

        // Assert
        namesThePlaceholder.Should().BeTrue();
        kept.Should().BeTrue();
        trace.ServiceEvent!.ActorUserId.Should().BeNull();
    }
}
