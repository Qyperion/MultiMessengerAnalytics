using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.Auth;

using System.ComponentModel.DataAnnotations;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Auth;

public class SignInInputAttributeTests
{
    [Fact]
    public void PhoneNumberInput_KeepsItsMessageWhenTheFormWritesItBack()
    {
        // Arrange
        var attribute = new PhoneNumberInputAttribute();

        // Act & Assert
        FailureMessageAfterFormRoundTrip(attribute, "abc").Should().Be(PhoneNumberInputAttribute.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyInput_IsLeftToTheRequiredCheck(string? value)
    {
        // Act & Assert
        new PhoneNumberInputAttribute().IsValid(value).Should().BeTrue();
    }

    // AntDesign's FormValidateHelper assigns ErrorMessage from itself before it validates a field.
    private static string? FailureMessageAfterFormRoundTrip(ValidationAttribute attribute, string value)
    {
        attribute.ErrorMessage = attribute.ErrorMessage;
        return attribute.GetValidationResult(value, new ValidationContext(new object()))?.ErrorMessage;
    }
}
