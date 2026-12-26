using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.Dashboards;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dashboards;

public class MainDashboardAccountCardTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AnAccountFieldTheProviderLeftEmpty_ReadsAsMissing(string? value)
    {
        // Arrange & Act
        var shown = MainDashboardComponent.ValueOrMissing(value);

        // Assert
        shown.Should().Be(Placeholder.Missing);
    }

    [Fact]
    public void AnAccountFieldWithAValue_IsShownAsIs()
    {
        // Arrange & Act
        var shown = MainDashboardComponent.ValueOrMissing("ostap_test");

        // Assert
        shown.Should().Be("ostap_test");
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("ostap_test", "@ostap_test")]
    public void AUsername_IsShownAsAHandle_AndAMissingOneStaysEmpty(string? username, string expected)
    {
        // Arrange & Act
        var shown = UsernameLabel.Of(username);

        // Assert
        shown.Should().Be(expected);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    public void TheProfileLine_DropsAMissingHandleAndNumber(string? username, string? phone)
    {
        // Arrange & Act
        var facts = MainDashboardComponent.FactsOf(username, phone);

        // Assert
        facts.Should().BeEmpty();
    }

    [Fact]
    public void TheProfileLine_ShowsTheHandle_AndThePhoneInInternationalForm()
    {
        // Arrange & Act
        var facts = MainDashboardComponent.FactsOf("ostap_test", "380001234567");

        // Assert
        facts.Should().Equal("@ostap_test", "+380001234567");
    }

    [Fact]
    public void TheDetails_OfACompleteAccount_LeaveTheHandleAndThePhoneToTheLine()
    {
        // Arrange
        var created = new DateTime(2026, 11, 22, 23, 43, 0);

        // Act
        var details = MainDashboardComponent.DetailsOf("214", "ostap_test", "Ostap", "Test", "380001234567", showsPhone: true, "session", created);

        // Assert
        details.Select(detail => detail.Label).Should().Equal("User ID", "First name", "Last name", "Session ID", "Session creation time");
        details.Select(detail => detail.Value).Should().StartWith(["214", "Ostap", "Test", "session"]);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void TheDetails_ShowAMissingHandleAsMissing_AndAHiddenNumberOnlyForASourceOfContacts(bool showsPhone, bool listsPhone)
    {
        // Arrange & Act
        var details = MainDashboardComponent.DetailsOf(null, "", "", null, "", showsPhone, sessionId: null, sessionCreatedAt: null);

        // Assert
        details.Should().ContainEquivalentOf(new MainDashboardComponent.AccountDetail("Username", Placeholder.Missing));
        details.Any(detail => detail.Label == "Phone").Should().Be(listsPhone);
        details.Where(detail => detail.Label != "Phone" && detail.Label != "Username").Select(detail => detail.Value)
            .Should().OnlyContain(value => value == Placeholder.Missing);
    }

    [Theory]
    [InlineData(true, null, true)]
    [InlineData(true, "380001234567", true)]
    [InlineData(false, "380001234567", true)]
    [InlineData(false, "", false)]
    [InlineData(false, null, false)]
    public void ThePhoneLine_StaysForASourceOfContacts_OrForANumberItHas(bool tellsContacts, string? phone, bool expected)
    {
        // Arrange & Act
        var shown = MainDashboardComponent.ShowsPhone(tellsContacts, phone);

        // Assert
        shown.Should().Be(expected);
    }
}
