namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A host the tests start, by its project and its launch profile.</summary>
/// <param name="ProjectFile">Relative to the repository.</param>
public sealed record HostProject(string ProjectFile, string LaunchProfile)
{
    /// <summary>The product's own host: the file providers are signed in to on it.</summary>
    public static HostProject Web { get; } = new(Path.Combine("src", "Web", "Web.csproj"), "MultiMessengerAnalytics.Web");

    /// <summary>The Web host's pipeline with the made-up live messenger added: the paths only a live provider takes.</summary>
    public static HostProject Synthetic { get; } = new(Path.Combine("tests", "E2E.Host", "E2E.Host.csproj"), "MultiMessengerAnalytics.E2E.Host");
}
