using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class PairStatRowsTests
{
    [Fact]
    public void SharesOfTextMessages_OfASideWithoutText_AreDashes_WithNoRatio()
    {
        // Arrange
        var date = new DateTime(2024, 1, 5, 10, 0, 0);
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", date, "ok"),
            TestMessages.Text("2", "u1", date.AddMinutes(1), "see you at the station"),
            new() { MessageId = "3", FromId = "u2", Date = date.AddMinutes(2), Media = new Media { Type = MediaType.Photo } },
        ];
        var chat = Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob());
        var (writer, sender) = (chat.UsersStatistics[1], chat.UsersStatistics[2]);

        // Act & Assert
        foreach (var row in new[] { PairStatRows.MicroShare, PairStatRows.LongShare })
        {
            row.ValueFunc(sender).Should().Be("—", row.StatName);
            row.ValueFunc(writer).Should().EndWith("%", row.StatName);
            ParticipantRatio.Format(row, writer, sender).Should().Be("—", row.StatName);
        }
        PairStatRows.ForwardedShare.ValueFunc(sender).Should().Be("0%", "a photo could have been forwarded");
    }
}
