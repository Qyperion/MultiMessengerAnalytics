using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Extensions;

public class PhotoExtensionsTests
{
    private const string Existing = "data:image/png;base64,old";
    private const string Fresh = "data:image/png;base64,new";

    public static TheoryData<string> Owners => [nameof(DtoUser), nameof(DtoChat), nameof(DtoChannel)];

    [Theory]
    [MemberData(nameof(Owners))]
    public void SetPhoto_WithoutPhoto_SetsIt(string owner)
    {
        // Arrange
        var target = Create(owner);

        // Act
        target.SetPhoto(Fresh);

        // Assert
        (target.Photo?.PhotoSrc).Should().Be(Fresh);
    }

    [Theory]
    [MemberData(nameof(Owners))]
    public void SetPhoto_OverExistingPhoto_KeepsItUnlessOverwriteIsAsked(string owner)
    {
        // Arrange
        var kept = Create(owner);
        kept.SetPhoto(Existing);
        var overwritten = Create(owner);
        overwritten.SetPhoto(Existing);

        // Act
        kept.SetPhoto(Fresh);
        overwritten.SetPhoto(Fresh, overwriteIfExists: true);

        // Assert
        (kept.Photo?.PhotoSrc).Should().Be(Existing);
        (overwritten.Photo?.PhotoSrc).Should().Be(Fresh);
    }

    [Theory]
    [MemberData(nameof(Owners))]
    public void SetPhoto_WithEmptySource_ChangesNothing(string owner)
    {
        // Arrange
        var empty = Create(owner);
        var withPhoto = Create(owner);
        withPhoto.SetPhoto(Existing);

        // Act
        empty.SetPhoto(string.Empty, overwriteIfExists: true);
        withPhoto.SetPhoto(null, overwriteIfExists: true);

        // Assert
        empty.Photo.Should().BeNull();
        (withPhoto.Photo?.PhotoSrc).Should().Be(Existing);
    }

    [Fact]
    public void SetPhoto_OnPhotoWithoutSource_FillsItAndKeepsTheLocation()
    {
        // Arrange
        var location = new TestPhotoLocation();
        var user = new DtoUser { Photo = new DtoPhoto { PhotoLocation = location } };

        // Act
        user.SetPhoto(Fresh);

        // Assert
        (user.Photo?.PhotoSrc).Should().Be(Fresh);
        (user.Photo?.PhotoLocation).Should().BeSameAs(location);
    }

    private static IHasPhoto Create(string owner) => owner switch
    {
        nameof(DtoUser) => new DtoUser(),
        nameof(DtoChat) => new DtoChat(),
        nameof(DtoChannel) => new DtoChannel(),
        _ => throw new ArgumentOutOfRangeException(nameof(owner), owner, null),
    };

    private sealed class TestPhotoLocation : IPhotoLocation;
}
