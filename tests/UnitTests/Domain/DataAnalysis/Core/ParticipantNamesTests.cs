using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class ParticipantNamesTests
{
    [Fact]
    public void NameOrDash_NamesARosterUser_AndDashesAnAuthorOutsideIt()
    {
        var nameById = ParticipantNames.ById(
        [
            new User { Id = "u1", FirstName = "Ann" },
            new User { Id = "u1", FirstName = "Duplicate" },
            new User { Id = string.Empty, FirstName = "No id" },
        ]);

        ParticipantNames.NameOrDash(nameById, "u1").Should().Be("Ann");
        ParticipantNames.NameOrDash(nameById, "u2").Should().Be("—");
        ParticipantNames.NameOrDash(nameById, string.Empty).Should().Be("—");
    }
}
