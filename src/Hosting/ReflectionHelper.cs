using Serilog;

using System.Reflection;

namespace MultiMessengerAnalytics.Hosting;

internal static class ReflectionHelper
{
    public static IReadOnlyCollection<T> ActivateAll<T>(Assembly[] assemblies)
    {
        var instances = new List<T>();
        foreach (var type in assemblies.SelectMany(LoadableTypes).Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(T))))
        {
            var constructor = type.GetConstructor(Type.EmptyTypes)
                ?? throw new NotSupportedException($"Type {type.Name} should have a parameterless constructor!");
            instances.Add((T)constructor.Invoke(null));
        }

        return instances;
    }

    private static IEnumerable<Type> LoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            Log.Warning(ex, "Some types of {Assembly} failed to load", assembly.FullName);
            return ex.Types.OfType<Type>();
        }
    }
}
