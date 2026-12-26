using System.Reflection;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <summary>The public properties a type declares not nullable: one that a constructor sets where the compiler cannot
/// see it, such as in a <see cref="Parallel.Invoke(Action[])"/> wave, is held to its annotation only by a test.</summary>
internal static class NonNullableProperties
{
    public static IReadOnlyList<PropertyInfo> Of(Type type)
    {
        var context = new NullabilityInfoContext();
        return
        [
            .. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => !property.PropertyType.IsValueType
                    && property.GetIndexParameters().Length == 0
                    && context.Create(property).ReadState == NullabilityState.NotNull),
        ];
    }

    public static IEnumerable<string> HoldingNullIn(object instance) =>
        Of(instance.GetType()).Where(property => property.GetValue(instance) is null).Select(property => property.Name);
}
