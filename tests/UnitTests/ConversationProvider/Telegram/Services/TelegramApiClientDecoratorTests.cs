using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Reflection;
using System.Runtime.CompilerServices;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Services;

public class TelegramApiClientDecoratorTests
{
    public static TheoryData<string> Decorators =>
    [
        nameof(FloodCooldownTelegramApiClient),
        nameof(RateLimitedTelegramApiClient),
        nameof(LoggingTelegramApiClient),
        nameof(ReconnectingTelegramApiClient),
    ];

    [Theory]
    [MemberData(nameof(Decorators))]
    public void IsAuthorized_ReturnsInnerClientValue(string decorator)
    {
        // Arrange
        var innerClient = new FakeTelegramApiClient { IsAuthorized = true };
        using var client = Create(decorator, innerClient);

        // Act
        var isAuthorized = client.IsAuthorized;

        // Assert
        isAuthorized.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(Decorators))]
    public void Dispose_DisposesInnerClientOnce(string decorator)
    {
        // Arrange
        var innerClient = new FakeTelegramApiClient();
        var client = Create(decorator, innerClient);

        // Act
        client.Dispose();
        client.Dispose();

        // Assert
        innerClient.DisposeCount.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(Decorators))]
    public void Constructor_WithoutInnerClient_Throws(string decorator)
    {
        // Act
        var act = () => Create(decorator, null!);

        // Assert
        act.Should().Throw<ArgumentNullException>();
    }

    public static TheoryData<string, string> CallsOfDecorators
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var decorator in Decorators)
                foreach (var call in Calls.Keys)
                    data.Add(decorator, call);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(CallsOfDecorators))]
    public async Task EveryCall_ReachesTheInnerClientAsItWasMade_AndItsAnswerComesBack(string decorator, string call)
    {
        // Arrange
        var method = Calls[call];
        var innerClient = DispatchProxy.Create<ITelegramApiClient, AnsweringClient>();
        var inner = (AnsweringClient)innerClient;
        using var client = Create(decorator, innerClient);
        using var stop = new CancellationTokenSource();
        object[] arguments = [.. method.GetParameters().Select(parameter => ArgumentOf(parameter, stop.Token))];

        // Act
        object? answer = await (dynamic)method.Invoke(client, arguments)!;

        // Assert
        inner.Asked.Should().BeSameAs(method);
        inner.Arguments.Should().Equal(arguments);
        answer.Should().BeSameAs(inner.Answer);
    }

    private static IReadOnlyDictionary<string, MethodInfo> Calls { get; } = typeof(ITelegramApiClient)
        .GetMethods()
        .Where(method => !method.IsSpecialName)
        .ToDictionary(method => $"{method.Name}({string.Join(", ", method.GetParameters().Select(parameter => parameter.Name))})");

    /// <summary>A value no other parameter of the call has.</summary>
    private static object ArgumentOf(ParameterInfo parameter, CancellationToken token) =>
        parameter.ParameterType == typeof(CancellationToken) ? token
        : parameter.ParameterType == typeof(int) ? parameter.Position + 1
        : parameter.ParameterType == typeof(long) ? parameter.Position + 1L
        : EmptyOf(parameter.ParameterType, parameter.Name!);

    private static object EmptyOf(Type type, string text) =>
        type == typeof(string) ? new string(text)
        : type.IsArray ? Array.CreateInstance(type.GetElementType()!, 1)
        : type.IsInterface ? Array.CreateInstance(type.GenericTypeArguments[0], 1)
        : RuntimeHelpers.GetUninitializedObject(type);

    private static TelegramApiClientDecorator Create(string decorator, ITelegramApiClient innerClient) => decorator switch
    {
        nameof(FloodCooldownTelegramApiClient) => new FloodCooldownTelegramApiClient(innerClient),
        nameof(RateLimitedTelegramApiClient) => new RateLimitedTelegramApiClient(innerClient, new RateLimitingSettings()),
        nameof(LoggingTelegramApiClient) => new LoggingTelegramApiClient(innerClient, new RecordingApiCallRecorder(), "session-1234567890"),
        nameof(ReconnectingTelegramApiClient) => new ReconnectingTelegramApiClient(innerClient, _ => Task.CompletedTask),
        _ => throw new ArgumentOutOfRangeException(nameof(decorator), decorator, null),
    };

    /// <summary>Answers any call at once with an empty result of its own.</summary>
    private class AnsweringClient : DispatchProxy
    {
        private static readonly MethodInfo FromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!;

        public MethodInfo? Asked { get; private set; }

        public object?[] Arguments { get; private set; } = [];

        public object? Answer { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var result = targetMethod!.ReturnType.GenericTypeArguments[0];
            (Asked, Arguments, Answer) = (targetMethod, args!, EmptyOf(result, "answer"));
            return FromResult.MakeGenericMethod(result).Invoke(null, [Answer]);
        }
    }
}
