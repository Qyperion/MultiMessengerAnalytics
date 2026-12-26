using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Circuit;

public class CircuitServicesTests
{
    [Fact]
    public void BeforeTheProviderIsSet_EveryQuestionIsAnsweredYes()
    {
        // Arrange
        var services = new CircuitServices();

        // Act & Assert
        services.Has(ProviderCapabilities.LiveUpdates).Should().BeTrue();
        services.Tells(ProviderData.Roster).Should().BeTrue();
    }

    [Fact]
    public void Has_AProviderWithoutTheCapability_SaysNo()
    {
        // Arrange
        var services = new CircuitServices
        {
            DataProvider = new FakeDataProvider { Capabilities = ProviderSets.AllCapabilities & ~ProviderCapabilities.Photos },
        };

        // Act & Assert
        services.Has(ProviderCapabilities.Photos).Should().BeFalse();
        services.Has(ProviderCapabilities.LiveUpdates).Should().BeTrue();
    }

    [Fact]
    public void Has_SeveralCapabilities_NeedsEveryOne()
    {
        // Arrange
        var services = new CircuitServices { DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.Photos } };

        // Act & Assert
        services.Has(ProviderCapabilities.Photos | ProviderCapabilities.LiveUpdates).Should().BeFalse();
    }

    [Fact]
    public void Tells_AProviderWithoutTheData_SaysNo_WhateverItCanBeAskedFor()
    {
        // Arrange
        var services = new CircuitServices
        {
            DataProvider = new FakeDataProvider { Data = ProviderSets.AllData & ~ProviderData.Albums },
        };

        // Act & Assert
        services.Tells(ProviderData.Albums).Should().BeFalse();
        services.Tells(ProviderData.Roster).Should().BeTrue();
        services.Has(ProviderSets.AllCapabilities).Should().BeTrue();
    }

    [Fact]
    public void Tells_SeveralKinds_NeedsEveryOne()
    {
        // Arrange
        var services = new CircuitServices { DataProvider = new FakeDataProvider { Data = ProviderData.Roster } };

        // Act & Assert
        services.Tells(ProviderData.Roster | ProviderData.CallKinds).Should().BeFalse();
    }

    [Fact]
    public void ServiceAccountIds_BeforeTheProviderIsSet_AreEmpty()
    {
        // Act & Assert
        new CircuitServices().ServiceAccountIds.Should().BeEmpty();
    }

    [Fact]
    public void ServiceAccountIds_AreThoseTheProvidersProfileLists()
    {
        // Arrange
        var services = new CircuitServices
        {
            DataProvider = new FakeDataProvider { ServiceAccountIds = new HashSet<string> { "900" } },
        };

        // Act & Assert
        services.ServiceAccountIds.Should().Equal("900");
    }
}
