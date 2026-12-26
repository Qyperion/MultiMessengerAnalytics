using MultiMessengerAnalytics.E2ETests.Infrastructure;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Golden;

/// <summary>The hand-counted world imported from its Telegram Desktop export, which keeps no counters of posts.</summary>
public class GoldenExportTests(SessionPage<GoldenExportSession> app) : GoldenNumbersTests(app), IClassFixture<SessionPage<GoldenExportSession>>
{
    protected override bool TellsPostCounters => false;
}

/// <summary>The hand-counted world served by the made-up live messenger, which tells everything.</summary>
public class GoldenLiveTests(SyntheticSessionPage<GoldenLiveSession> app) : GoldenNumbersTests(app), IClassFixture<SyntheticSessionPage<GoldenLiveSession>>
{
    protected override bool TellsPostCounters => true;
}
