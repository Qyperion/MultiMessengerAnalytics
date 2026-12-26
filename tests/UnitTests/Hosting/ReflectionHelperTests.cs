using AwesomeAssertions;

using MultiMessengerAnalytics.Hosting;

using System.Reflection;
using System.Reflection.Emit;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting;

public class ReflectionHelperTests
{
    [Fact]
    public void ActivateAll_WithConcreteImplementationsInSuppliedAssembly_ReturnsInstances()
    {
        // Arrange
        var assemblies = new[] { typeof(ReflectionHelperTests).Assembly };

        // Act
        var instances = ReflectionHelper.ActivateAll<IConcreteReflectionTarget>(assemblies);

        // Assert
        instances.Select(instance => instance.GetType()).Should().BeEquivalentTo(
            [typeof(FirstConcreteReflectionTarget), typeof(SecondConcreteReflectionTarget)]);
    }

    [Fact]
    public void ActivateAll_WithOnlyAbstractOrInterfaceTargets_ReturnsEmptyCollection()
    {
        // Arrange
        var assemblies = new[] { typeof(ReflectionHelperTests).Assembly };

        // Act
        var instances = ReflectionHelper.ActivateAll<IIgnoredReflectionTarget>(assemblies);

        // Assert
        instances.Should().BeEmpty();
    }

    [Fact]
    public void ActivateAll_WithImplementationWithoutPublicParameterlessConstructor_Throws()
    {
        // Arrange
        var assemblies = new[] { typeof(ReflectionHelperTests).Assembly };

        // Act
        var act = () => ReflectionHelper.ActivateAll<IConstructorReflectionTarget>(assemblies);

        // Assert
        act.Should().Throw<NotSupportedException>()
            .WithMessage("Type ReflectionTargetWithoutPublicParameterlessConstructor should have a parameterless constructor!");
    }

    [Fact]
    public void ActivateAll_WithMultipleAssemblies_AggregatesInstancesInAssemblyScanOrder()
    {
        // Arrange
        var firstAssembly = CreateDynamicAssemblyWithTarget("FirstAssemblyOrderTarget");
        var secondAssembly = CreateDynamicAssemblyWithTarget("SecondAssemblyOrderTarget");
        var assemblies = new[] { secondAssembly, firstAssembly };

        // Act
        var instances = ReflectionHelper.ActivateAll<IAssemblyOrderReflectionTarget>(assemblies);

        // Assert
        instances.Select(instance => instance.GetType().Name).Should().Equal(
            "SecondAssemblyOrderTarget",
            "FirstAssemblyOrderTarget");
    }

    private static Assembly CreateDynamicAssemblyWithTarget(string typeName)
    {
        var assemblyName = new AssemblyName($"{typeName}.{Guid.NewGuid():N}");
        var assemblyBuilder = AssemblyBuilder.DefineDynamicAssembly(assemblyName, AssemblyBuilderAccess.Run);
        var moduleBuilder = assemblyBuilder.DefineDynamicModule($"{typeName}.Module");
        var typeBuilder = moduleBuilder.DefineType(typeName, TypeAttributes.Public | TypeAttributes.Class);

        typeBuilder.AddInterfaceImplementation(typeof(IAssemblyOrderReflectionTarget));
        typeBuilder.DefineDefaultConstructor(MethodAttributes.Public);
        _ = typeBuilder.CreateType();

        return assemblyBuilder;
    }

    private interface IConcreteReflectionTarget;

    private sealed class FirstConcreteReflectionTarget : IConcreteReflectionTarget
    {
        public FirstConcreteReflectionTarget()
        {
        }
    }

    private sealed class SecondConcreteReflectionTarget : IConcreteReflectionTarget
    {
        public SecondConcreteReflectionTarget()
        {
        }
    }

    private interface IIgnoredReflectionTarget;

    private interface IIgnoredDerivedReflectionTarget : IIgnoredReflectionTarget;

    private abstract class AbstractIgnoredReflectionTarget : IIgnoredReflectionTarget;

    private interface IConstructorReflectionTarget;

    private sealed class ReflectionTargetWithoutPublicParameterlessConstructor(string value) : IConstructorReflectionTarget
    {
        public string Value { get; } = value;
    }

    public interface IAssemblyOrderReflectionTarget;
}
