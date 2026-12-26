using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Account;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Account;

public class AccountAvatarTests
{
    [Theory]
    [InlineData("Арина Тополя Тестова", "АТ")]
    [InlineData("Olive", "O")]
    [InlineData("42", "")]
    public void InitialsOf_KeepsAtMostTheFirstTwo(string name, string initials) =>
        AccountAvatarComponent.InitialsOf(name).Should().Be(initials);
}
