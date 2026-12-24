using System.Reflection;
using FluentAssertions;
using SceneLog.Platform;
using Xunit;

namespace SceneLog.Tests.Platform;

/// <summary>
/// Les interfaces de SceneLog.Platform ne doivent exposer AUCUN type Dalamud :
/// un view model qui en dépend se teste sans le jeu. Test par réflexion sur
/// toutes les interfaces du namespace (méthodes, propriétés, événements,
/// y compris arguments génériques et tableaux).
/// </summary>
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
            // Dalamud n'est pas chargeable dans le contexte de test : certains types
            // de l'assembly échouent au chargement. Les interfaces de Platform ne
            // dépendant d'AUCUN type Dalamud, elles restent chargeables — c'est
            // précisément ce que ce test vérifie.
            return ex.Types
                .Where(t => t is not null && t.IsInterface && t.Namespace == "SceneLog.Platform")
                .Cast<Type>()
                .ToArray();
        }
    }

    [Fact]
    public void LesInterfacesAttenduesExistent()
    {
        // Garde-fou : si le namespace était vide ou renommé, le test ne doit pas
        // passer silencieusement.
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

    /// <summary>Type lui-même puis, récursivement, ses arguments génériques et son élément (tableaux).</summary>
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
