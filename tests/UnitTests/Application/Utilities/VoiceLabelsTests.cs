using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class VoiceLabelsTests
{
    private static readonly MediaTypeSet VoiceOnly = MediaTypeSet.Of([MediaType.VoiceMsg, MediaType.Photo]);

    [Fact]
    public void ASourceWithVideoMessages_KeepsEveryName()
    {
        // Act
        var labels = VoiceLabels.For(MediaTypeSet.Attachments);

        // Assert
        labels.Tab.Should().Be("Voice/video messages");
        labels.Messages.Should().Be("Voice and video messages");
        labels.Card.Should().Be("Voice & video");
        labels.ByUser.Should().Be("Voice & video by user");
        labels.ByMember.Should().Be("Voice & video by member");
        labels.CompositionBucket.Should().Be("voice/video");
        labels.NoneIn("in this chat").Should().Be("No voice or video messages in this chat.");
    }

    [Fact]
    public void ASourceWithoutVideoMessages_NamesVoiceAlone()
    {
        // Act
        var labels = VoiceLabels.For(VoiceOnly);

        // Assert
        labels.Tab.Should().Be("Voice messages");
        labels.Messages.Should().Be("Voice messages");
        labels.Card.Should().Be("Voice messages");
        labels.ByUser.Should().Be("Voice messages by user");
        labels.ByMember.Should().Be("Voice messages by member");
        labels.CompositionBucket.Should().Be("voice");
        labels.NoneIn("in this chat").Should().Be("No voice messages in this chat.");
    }

    [Fact]
    public void CompositionLabels_FollowTheSource_InTheVoiceBucketAlone()
    {
        // Act
        var labels = CompositionCategoryLabels.For(VoiceOnly);

        // Assert
        labels[MessageCompositionCategory.VoiceVideo].Should().Be("Voice messages");
        Enum.GetValues<MessageCompositionCategory>()
            .Where(category => labels[category] != CompositionCategoryLabels.ByCategory[category])
            .Should().Equal(MessageCompositionCategory.VoiceVideo);
        CompositionCategoryLabels.For(MediaTypeSet.Attachments).Should().BeSameAs(CompositionCategoryLabels.ByCategory);
    }
}
