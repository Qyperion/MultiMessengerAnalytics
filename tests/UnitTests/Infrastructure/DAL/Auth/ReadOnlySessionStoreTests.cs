using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Auth;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Auth;

public class ReadOnlySessionStoreTests
{
    private static readonly string[] Writes = [nameof(ISessionStore.Upsert), nameof(ISessionStore.Remove)];

    private static readonly string[] Reads = [nameof(ISessionStore.List), nameof(ISessionStore.Get)];

    [Fact]
    public void EveryMemberOfTheStore_IsAReadOrAWrite() =>
        typeof(ISessionStore).GetMethods().Select(method => method.Name).Should().BeEquivalentTo([.. Reads, .. Writes]);

    [Fact]
    public void OnlyTheReads_ReachTheStore_AndTheirAnswerIsTheStoresOwn()
    {
        // Arrange
        var (inner, record) = RecordingProxy<ISessionStore>.Create();
        var store = new ReadOnlySessionStore(inner);

        // Act & Assert
        foreach (var method in typeof(ISessionStore).GetMethods())
        {
            var answer = RecordingProxy<ISessionStore>.Call(store, method);
            if (Reads.Contains(method.Name))
                answer.Should().BeSameAs(record.Answer);
        }

        record.Calls.Should().BeEquivalentTo(Reads);
    }
}
