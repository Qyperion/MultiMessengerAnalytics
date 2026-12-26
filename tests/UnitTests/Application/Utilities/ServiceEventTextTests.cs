using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class ServiceEventTextTests
{
    [Fact]
    public void EveryKind_HasANameOfItsOwn_ButTheOneTheSourceNames()
    {
        // Act
        var unnamed = Enum.GetValues<ServiceEventKind>().Where(kind => ServiceEventText.NameOf(kind, otherName: null) is null);

        // Assert
        unnamed.Should().Equal(ServiceEventKind.Other);
        ServiceEventText.NameOf(ServiceEventKind.Other, "SuggestProfilePhoto").Should().Be("Suggest profile photo");
    }
}
