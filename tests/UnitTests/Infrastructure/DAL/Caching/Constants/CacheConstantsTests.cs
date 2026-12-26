using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;

using System.Reflection;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Caching.Constants;

public class CacheConstantsTests
{
    [Fact]
    public void AllStoreNames_CoversEveryStoreNameConstant()
    {
        // Arrange & Act
        var declaredStores = typeof(CacheConstants)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral
                && field.FieldType == typeof(string)
                && field.Name.EndsWith("StoreName", StringComparison.Ordinal))
            .Select(field => (string)field.GetValue(null)!)
            .ToList();

        // Assert
        CacheConstants.AllStoreNames.Should().BeEquivalentTo(declaredStores);
    }

    [Fact]
    public void AllStoreNames_HasNoDuplicates()
    {
        // Act & Assert
        CacheConstants.AllStoreNames.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void EntryIds_KeepTheKeysOfStoredRecords()
    {
        // Act & Assert
        CacheConstants.BasicUserInfoEntryId.Should().Be("MyUserInfoStep");
        CacheConstants.ConversationsListEntryId.Should().Be("MyConversationsStep");
    }

    [Fact]
    public void SummaryStores_GiveEveryDialogKindItsOwnCacheStore()
    {
        // Act
        var stores = Enum.GetValues<DialogKind>().Select(CacheConstants.SummaryStoreOf).ToList();

        // Assert
        stores.Should().OnlyHaveUniqueItems().And.BeSubsetOf(CacheConstants.AllStoreNames);
        stores.Should().BeEquivalentTo(CacheConstants.SummaryStores.Select(store => store.StoreName));
    }
}
