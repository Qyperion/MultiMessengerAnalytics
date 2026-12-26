using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Caching.Services;

public class ReadOnlyCacheServiceTests
{
    private static readonly string[] Writes =
    [
        nameof(ICacheService.Save),
        nameof(ICacheService.SaveRaw),
        nameof(ICacheService.SaveRawSync),
        nameof(ICacheService.SaveRawBatch),
        nameof(ICacheService.ReplaceRaw),
        nameof(ICacheService.Delete),
        nameof(ICacheService.DeleteByPrefix),
        nameof(ICacheService.ClearAll),
    ];

    private static readonly string[] Reads =
    [
        nameof(ICacheService.TryGet),
        nameof(ICacheService.GetAll),
        nameof(ICacheService.GetByIds),
        nameof(ICacheService.GetRaw),
        nameof(ICacheService.GetRawStrict),
        nameof(ICacheService.GetEntrySizes),
        nameof(ICacheService.GetIds),
    ];

    public static TheoryData<string> WriteNames => [.. Writes];

    public static TheoryData<string> ReadNames => [.. Reads];

    [Fact]
    public void EveryMemberOfTheStore_IsAReadOrAWrite() =>
        typeof(ICacheService).GetMethods().Select(method => method.Name).Should().BeEquivalentTo([.. Reads, .. Writes]);

    [Theory]
    [MemberData(nameof(WriteNames))]
    public async Task AWrite_NeverReachesTheStore_AndSaysItWroteNothing(string name)
    {
        // Arrange
        var (inner, record) = RecordingProxy<ICacheService>.Create();
        using var cache = new ReadOnlyCacheService(inner);

        // Act
        var answer = RecordingProxy<ICacheService>.Call(cache, typeof(ICacheService).GetMethod(name)!);

        // Assert
        record.Calls.Should().BeEmpty();
        if (answer is Task<bool> written)
            (await written).Should().BeFalse();
        else if (answer is Task done)
            done.IsCompletedSuccessfully.Should().BeTrue();
        else
            answer.Should().Be(false);
    }

    [Theory]
    [MemberData(nameof(ReadNames))]
    public void ARead_IsTheStoresOwn(string name)
    {
        // Arrange
        var (inner, record) = RecordingProxy<ICacheService>.Create();
        using var cache = new ReadOnlyCacheService(inner);

        // Act
        var answer = RecordingProxy<ICacheService>.Call(cache, typeof(ICacheService).GetMethod(name)!);

        // Assert
        record.Calls.Should().Equal(name);
        answer.Should().BeSameAs(record.Answer);
    }
}
