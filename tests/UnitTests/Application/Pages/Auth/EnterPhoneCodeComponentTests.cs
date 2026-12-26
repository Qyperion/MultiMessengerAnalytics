using AntDesign;

using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Auth;

public class EnterPhoneCodeComponentTests
{
    private const string Phone = "+380001234567";

    private static readonly CodeDelivery SmsWord = new(CodeChannel.Sms, CodeLength: null) { CodeIsText = true };

    public static TheoryData<CodeDelivery?, string, string> TakenCodes => new()
    {
        { new(CodeChannel.Call, CodeLength: 4), "0123", "0123" },
        { new(CodeChannel.App, CodeLength: 5), "04712", "04712" },
        { new(CodeChannel.Sms, CodeLength: 6), "047 123", "047123" },
        { new(CodeChannel.App, CodeLength: null), "0471", "0471" },
        { null, "04712", "04712" },
        { SmsWord, "Apple", "Apple" },
        { SmsWord, " blue Sky river ", "blue Sky river" },
    };

    [Theory]
    [MemberData(nameof(TakenCodes))]
    public async Task ATypedCode_GoesToTheProviderAsTheRuleReadsIt(CodeDelivery? delivery, string typed, string sent)
    {
        // Arrange
        using var step = Step(delivery);

        // Act
        await step.Type(typed);

        // Assert
        step.Check(typed).Should().BeNull();
        step.Create().Should().Be(new PhoneCodeAuthProvider(Phone) { Code = sent });
    }

    public static TheoryData<CodeDelivery?, string?, string> RejectedCodes => new()
    {
        { new(CodeChannel.Call, CodeLength: 4), "012", "Enter the 4-digit code you were sent." },
        { new(CodeChannel.Call, CodeLength: 4), "01234", "Enter the 4-digit code you were sent." },
        { new(CodeChannel.App, CodeLength: 5), "", "Enter the 5-digit code you were sent." },
        { null, "Apple", "Enter the digits of the code you were sent." },
        { SmsWord, "   ", "Enter the word or phrase from the SMS." },
    };

    [Theory]
    [MemberData(nameof(RejectedCodes))]
    public async Task ACodeTheRuleDoesNotTake_IsTurnedDownWithTheRulesOwnMessage(CodeDelivery? delivery, string? typed, string message)
    {
        // Arrange
        using var step = Step(delivery);

        // Act
        await step.Type(typed);

        // Assert
        step.Check(typed).Should().Be(message);
        step.Create().Should().BeNull();
    }

    [Fact]
    public async Task AResendThatSendsAWord_ChangesTheHintAndTheCheckTogether()
    {
        // Arrange
        using var step = Step(new CodeDelivery(CodeChannel.App, CodeLength: 5));
        var digitsHint = step.Hint;

        // Act
        step.Resend(SmsWord);
        await step.Type("Apple");

        // Assert
        step.Hint.Should().NotBe(digitsHint).And.Contain("word or a phrase");
        step.Check("Apple").Should().BeNull();
        step.Create().Should().Be(new PhoneCodeAuthProvider(Phone) { Code = "Apple" });
    }

    [Fact]
    public async Task ACodeTypedKeyByKey_ReachesTheFormsModelOnlyOnceItIsComplete()
    {
        // Arrange
        using var step = Step(new CodeDelivery(CodeChannel.Sms, CodeLength: 5));
        List<string?> modelAfterEachKey = [];

        // Act
        foreach (var typed in new[] { "2", "24", "246", "2468", "24680" })
        {
            await step.Type(typed);
            modelAfterEachKey.Add(step.ModelCode);
        }

        // Assert
        modelAfterEachKey.Should().Equal(null, null, null, null, "24680");
        step.Create().Should().Be(new PhoneCodeAuthProvider(Phone) { Code = "24680" });
    }

    [Fact]
    public async Task ANewCodeTypedAfterOneTurnedDown_LeavesTheModelAlone_UntilItIsComplete()
    {
        // Arrange
        using var step = Step(new CodeDelivery(CodeChannel.Sms, CodeLength: 5));
        await step.Type("11111");

        // Act
        await step.Type("");
        await step.Type("2");
        await step.Type("24");
        var whileTyping = step.ModelCode;
        await step.Type("24680");

        // Assert
        whileTyping.Should().Be("11111");
        step.ModelCode.Should().Be("24680");
    }

    [Fact]
    public async Task ACodeThatGoesOnEnter_IsCheckedAndSentAsTyped_WithoutTheModel()
    {
        // Arrange
        using var step = Step(new CodeDelivery(CodeChannel.App, CodeLength: null));

        // Act
        await step.Type("0471");

        // Assert
        step.ModelCode.Should().BeNull();
        step.Check(value: null).Should().BeNull();
        step.Create().Should().Be(new PhoneCodeAuthProvider(Phone) { Code = "0471" });
    }

    private static TestEnterPhoneCode Step(CodeDelivery? delivery)
    {
        var step = new TestEnterPhoneCode(delivery);
        step.Apply();
        return step;
    }

    private sealed class TestEnterPhoneCode : EnterPhoneCodeComponent
    {
        public TestEnterPhoneCode(CodeDelivery? delivery)
        {
            Phone = EnterPhoneCodeComponentTests.Phone;
            Delivery = delivery;
        }

        public string Hint => Rule.Hint;

        public string? ModelCode => Model.Code;

        public void Apply() => OnParametersSet();

        public void Resend(CodeDelivery delivery)
        {
            Delivery = delivery;
            OnParametersSet();
        }

        public Task Type(string? value) => OnCodeInput(new ChangeEventArgs { Value = value });

        public PhoneCodeAuthProvider? Create() => CreateAuthProvider();

        public string? Check(string? value) =>
            CodeRules.Single().Validator(new FormValidationContext { Value = value, FieldName = nameof(FormModel.Code) })?.ErrorMessage;
    }
}
