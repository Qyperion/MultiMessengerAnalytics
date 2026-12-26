using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Dialog;

public class DialogAnalysisResultTests
{
    [Theory]
    [InlineData(2, DialogKind.Private, SourceData.All)]
    [InlineData(2, DialogKind.Private, SourceData.None)]
    [InlineData(8, DialogKind.Group, SourceData.All)]
    [InlineData(8, DialogKind.Group, SourceData.None)]
    public void Constructor_SetsEveryPropertyNotDeclaredNullable(int userCount, DialogKind kind, SourceData knownData)
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(userCount, includeMembershipEvents: true, includeReactorIdentities: true);

        // Act
        var result = new DialogAnalysisResult(
            "dialog", "Dialog", messages, users, new StatisticsConfiguration { KnownData = knownData }, kind);

        // Assert
        NonNullableProperties.Of(typeof(DialogAnalysisResult)).Select(property => property.Name).Should()
            .Contain(nameof(DialogAnalysisResult.MemberRoles)).And.NotContain(nameof(DialogAnalysisResult.Forwards));
        NonNullableProperties.HoldingNullIn(result).Should().BeEmpty();
    }
}
