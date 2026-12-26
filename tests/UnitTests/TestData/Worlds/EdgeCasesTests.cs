using AwesomeAssertions;

using MultiMessengerAnalytics.TestData.Worlds;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestData.Worlds;

public class EdgeCasesTests
{
    public static TheoryData<string> Imported { get; } = [.. EdgeCases.All.Where(edge => !edge.IsPassedOver).Select(edge => edge.Name)];

    [Theory]
    [MemberData(nameof(Imported))]
    public async Task AnEdgeCase_IsImportedWhole_AndAnalyzedWithoutAnError(string name)
    {
        // Arrange
        var edge = EdgeCases.All.Single(candidate => candidate.Name == name);
        var imported = await ImportedTelegramExport.OfAsync(EdgeCases.WorldOf(edge));
        var conversation = imported.Conversations.Should().ContainSingle().Subject;

        // Act
        var analysis = await imported.AnalyzeAsync(conversation);

        // Assert
        imported.Summary.Skipped.Should().BeEmpty();
        conversation.Messages.Should().HaveCount(edge.Chat.History.Count);
        analysis.ParticipantsStatistics.Should().NotBeEmpty();
    }

    [Fact]
    public async Task EveryImportedEdgeCase_IsImportedTogether()
    {
        // Arrange
        var world = EdgeCases.World();

        // Act
        var imported = await ImportedTelegramExport.OfAsync(world);

        // Assert
        imported.Summary.Skipped.Should().BeEmpty();
        imported.Conversations.Should().HaveCount(world.Chats.Count);
    }

    [Fact]
    public async Task TheChatsTheAppPassesOver_AreNamedAmongTheSkipped_AndTheRestIsImported()
    {
        // Arrange
        var world = EdgeCases.PassedOver();

        // Act
        var imported = await ImportedTelegramExport.OfAsync(world);

        // Assert
        imported.Summary.Skipped.Should().HaveCount(2).And.OnlyContain(skip => skip.Count == 1, "a group over the limit and a left group are each skipped");
        imported.Conversations.Should().ContainSingle().Which.Messages.Should().HaveCount(world.Chats[0].History.Count);
    }
}
