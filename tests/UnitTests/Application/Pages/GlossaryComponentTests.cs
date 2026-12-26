using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages;

public class GlossaryComponentTests
{
    [Theory]
    [InlineData(GlossaryScope.All)]
    [InlineData(GlossaryScope.PrivateChats)]
    [InlineData(GlossaryScope.Groups)]
    [InlineData(GlossaryScope.Channels)]
    [InlineData(GlossaryScope.Global)]
    public void Facts_CountTheMetricsOfTheChosenScope(GlossaryScope scope)
    {
        // Arrange
        var glossary = Glossary(scope);

        // Act
        var facts = glossary.ShownFacts;

        // Assert
        facts.Should().StartWith($"{glossary.ShownRows} metrics · ");
    }

    [Fact]
    public void Facts_ComeToFewerMetrics_OnceAScopeIsChosen() =>
        Glossary(GlossaryScope.Channels).ShownRows.Should().BeLessThan(Glossary(GlossaryScope.All).ShownRows);

    [Fact]
    public void Facts_IgnoreTheSearch()
    {
        // Arrange
        var glossary = Glossary(GlossaryScope.Groups);
        var before = glossary.ShownFacts;

        // Act
        glossary.SearchFor("gini");

        // Assert
        glossary.ShownRows.Should().Be(1);
        glossary.ShownFacts.Should().Be(before);
    }

    [Fact]
    public void PlacesNote_StandsInTheSimpleViewAlone()
    {
        // Act & Assert
        Glossary(GlossaryScope.All, UserSettings.SimpleView).ShownPlacesNote.Should().Contain("Full view");
        Glossary(GlossaryScope.All, UserSettings.Default).ShownPlacesNote.Should().BeNull();
    }

    private static ProbeGlossary Glossary(GlossaryScope scope, UserSettings settings = UserSettings.Default)
    {
        var glossary = TestCircuit.Inject(new ProbeGlossary(), new ScopedAppState { Settings = settings });
        glossary.Choose(scope);
        return glossary;
    }

    private sealed class ProbeGlossary : GlossaryComponent
    {
        public void Choose(GlossaryScope scope) => Scope = scope;

        public void SearchFor(string text) => SearchText = text;

        public string ShownFacts => Facts;

        public int ShownRows => Sections.Sum(section => section.Rows.Count);

        public string? ShownPlacesNote => PlacesNote;
    }
}
