using System.Reflection;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

/// <summary>Stands in for any interface: keeps the names of the members called on it and answers each with an empty
/// result of its own, so a caller that hands the answer on hands on the very same object.</summary>
internal class RecordingProxy<TInterface> : DispatchProxy where TInterface : class
{
    private readonly List<string> _calls = [];

    /// <summary>The last answer, to tell from another empty one.</summary>
    public object? Answer { get; private set; }

    public IReadOnlyList<string> Calls => _calls;

    public static (TInterface Stand, RecordingProxy<TInterface> Record) Create()
    {
        var stand = Create<TInterface, RecordingProxy<TInterface>>();
        return (stand, (RecordingProxy<TInterface>)(object)stand);
    }

    /// <summary>Calls the method with an argument of each parameter's type, whatever it is.</summary>
    public static object? Call(TInterface target, MethodInfo method) =>
        method.Invoke(target, [.. method.GetParameters().Select(parameter => ArgumentOf(parameter.ParameterType))]);

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);

        _calls.Add(targetMethod.Name);
        Answer = AnswerOf(targetMethod.ReturnType);
        return Answer;
    }

    private static object? AnswerOf(Type type)
    {
        if (type == typeof(void))
            return null;
        if (type == typeof(Task))
            return new TaskCompletionSource().Task;
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
        {
            var source = Activator.CreateInstance(typeof(TaskCompletionSource<>).MakeGenericType(type.GenericTypeArguments))!;
            return source.GetType().GetProperty(nameof(TaskCompletionSource<>.Task))!.GetValue(source);
        }

        return ArgumentOf(type);
    }

    private static object? ArgumentOf(Type type) =>
        type == typeof(string) ? "value"
        : type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>) ? Array.CreateInstance(type.GenericTypeArguments[0], 1)
        : type.IsArray ? Array.CreateInstance(type.GetElementType()!, 1)
        : Activator.CreateInstance(type);
}
