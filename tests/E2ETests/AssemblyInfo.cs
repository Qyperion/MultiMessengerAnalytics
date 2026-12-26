using MultiMessengerAnalytics.E2ETests.Infrastructure;

using Xunit;
using Xunit.Sdk;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(AppHost))]
[assembly: AssemblyFixture(typeof(AppBrowser))]
[assembly: AssemblyFixture(typeof(SyntheticHost))]

// One host serves the file providers' classes and one the made-up live messenger's, each class in a browser context of
// its own; a few classes at a time keep the run short without crowding the machine.
[assembly: Parallelization(Mode = ParallelMode.Collections, MaxThreads = 4)]
