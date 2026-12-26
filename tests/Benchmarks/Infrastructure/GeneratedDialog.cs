using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Live;
using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.Benchmarks.Infrastructure;

/// <summary>The chat of every day for years of the large generated world, as a live messenger serves it: the same
/// messages on every machine, and no one's private history on disk.</summary>
public static class GeneratedDialog
{
    public static BenchmarkData Load()
    {
        var world = WorldGenerator.Create(WorldGenerator.StandardSeed, WorldSize.Large);
        var account = LiveAccount.Of(world, world.Owner);
        var chat = account.Chats.Single(chat => chat.Source.Kind == ChatKind.Private && chat.Source.Id == WorldGenerator.DailyPartner.Id);

        return new BenchmarkData
        {
            DialogId = chat.Id,
            DialogName = chat.Source.Name,
            Users = [.. chat.Source.Members.Select(member => account.People.UserOf(member).ToDomain())],
            Messages = [.. Enumerable.Range(0, chat.Count).Select(index => chat.MessageAt(index).ToDomain(ZoneTimeline.Utc))],
        };
    }
}
