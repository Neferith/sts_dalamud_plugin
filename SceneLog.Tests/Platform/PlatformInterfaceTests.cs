using System.Reflection;
using FluentAssertions;
using SceneLog.Platform;
using Xunit;

namespace SceneLog.Tests.Platform;

/// <summary>Vérifie que les interfaces Platform n'exposent aucun type Dalamud.</summary>
public sealed class PlatformInterfaceTests
{
    private static readonly Type[] Interfaces = LoadPlatformInterfaces();

    private static Type[] LoadPlatformInterfaces()
    {
        try
        {
            return typeof(IMainThread).Assembly.GetTypes()
                .Where(t => t.IsInterface && t.Namespace == "SceneLog.Platform")
                .ToArray();
        }
        catch (ReflectionTypeLoadException ex)
        {
            // Dans le contexte de test, les types dépendant de Dalamud peuvent ne pas se charger.
            // Ces interfaces doivent rester chargeables parce qu'elles en sont indépendantes.
            return ex.Types
                .Where(t => t is not null && t.IsInterface && t.Namespace == "SceneLog.Platform")
                .Cast<Type>()
                .ToArray();
        }
    }

    [Fact]
    public void LesInterfacesAttenduesExistent()
    {
        // Garde-fou : un namespace vide ou renommé ne doit pas faire passer le test silencieusement.
        Interfaces.Select(t => t.Name).Should().Contain(
            new[] { "IMainThread", "ISceneLogLogger", "IGameContext" });
    }

    [Fact]
    public void AucuneInterfaceNExposeUnTypeDalamud()
    {
        foreach (var interfaceType in Interfaces)
        {
            var exposed = new List<Type>();

            foreach (var method in interfaceType.GetMethods())
            {
                exposed.Add(method.ReturnType);
                exposed.AddRange(method.GetParameters().Select(p => p.ParameterType));
            }
            foreach (var property in interfaceType.GetProperties())
                exposed.Add(property.PropertyType);
            foreach (var eventInfo in interfaceType.GetEvents())
                exposed.Add(eventInfo.EventHandlerType!);
            exposed.AddRange(interfaceType.GetInterfaces());

            foreach (var type in exposed.SelectMany(WithGenericArguments))
            {
                type.FullName.Should().NotStartWith("Dalamud",
                    $"{interfaceType.Name} expose {type.FullName} : les interfaces de Platform doivent rester sans type Dalamud");
            }
        }
    }

    private static IEnumerable<Type> WithGenericArguments(Type type)
    {
        yield return type;
        if (type.HasElementType)
        {
            foreach (var inner in WithGenericArguments(type.GetElementType()!))
                yield return inner;
        }
        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                foreach (var inner in WithGenericArguments(argument))
                    yield return inner;
            }
        }
    }
}
