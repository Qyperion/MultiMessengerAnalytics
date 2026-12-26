using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class InteractionNetworkViewTests
{
    [Fact]
    public void WithoutEdges_HasNothingToDraw()
    {
        // Act
        var view = new NetworkViewProbe([]);

        // Assert
        view.Selection.Should().BeNull();
    }

    private sealed class NetworkViewProbe : InteractionNetworkViewComponent
    {
        public NetworkViewProbe(InteractionEdge[] edges)
        {
            Edges = edges;
            NodeWeights = ThreeMemberChat.MessageCounts;
            OnParametersSet();
        }

        public InteractionNetworkSelection? Selection => Network;
    }
}
