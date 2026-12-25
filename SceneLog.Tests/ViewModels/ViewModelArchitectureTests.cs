using System.Reflection;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FluentAssertions;
using SceneLog.Di;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>
/// Architecture des view models : aucun constructeur, champ ou membre public de
/// SceneLog.ViewModels n'utilise un type Dalamud (test par réflexion), et
/// MakeExportViewModel et MakeSceneViewModel renvoient une NOUVELLE instance à chaque appel.
/// </summary>
public sealed class ViewModelArchitectureTests
{
    // ---------------------------------------------------------------- Sans Dalamud

    private static readonly Type[] ViewModelTypes = LoadViewModelTypes();

    private static Type[] LoadViewModelTypes()
    {
        try
        {
            return typeof(ExportViewModel).Assembly.GetTypes()
                .Where(t => t.Namespace == "SceneLog.ViewModels")
                .ToArray();
        }
        catch (ReflectionTypeLoadException ex)
        {
            // Sans Dalamud chargeable, seuls les types indépendants de Dalamud se chargent —
            // précisément ceux que ce test vérifie.
            return ex.Types
                .Where(t => t is not null && t.Namespace == "SceneLog.ViewModels")
                .Cast<Type>()
                .ToArray();
        }
    }

    [Fact]
    public void LesViewModelsAttendusExistent()
    {
        // Garde-fou : si le namespace était vide ou renommé, le test ne doit pas
        // passer silencieusement.
        ViewModelTypes.Select(t => t.Name).Should().Contain(
            new[]
            {
                "ExportViewModel", "ExportSession", "SceneViewModel",
                "LibraryStore", "RecordingViewModel", "ParticipantsViewModel",
            });
    }

    [Fact]
    public void AucunMembreDesViewModelsNUtiliseUnTypeDalamud()
    {
        foreach (var type in ViewModelTypes)
        {
            var exposed = new List<Type>();

            foreach (var ctor in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                exposed.AddRange(ctor.GetParameters().Select(p => p.ParameterType));

            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                exposed.Add(field.FieldType);

            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                exposed.Add(method.ReturnType);
                exposed.AddRange(method.GetParameters().Select(p => p.ParameterType));
            }

            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                exposed.Add(property.PropertyType);

            foreach (var eventInfo in type.GetEvents(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                exposed.Add(eventInfo.EventHandlerType!);

            exposed.AddRange(type.GetInterfaces());

            foreach (var exposedType in exposed.SelectMany(WithGenericArguments))
            {
                exposedType.FullName.Should().NotStartWith("Dalamud",
                    $"{type.Name} expose {exposedType.FullName} : un view model doit se tester sans le jeu");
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

    // ---------------------------------------------------------------- Factory

    /// <summary>
    /// Proxy dynamique pour les services Dalamud : retourne des valeurs par défaut,
    /// sauf ConfigDirectory qui pointe vers un dossier temporaire. Permet de
    /// construire le conteneur sans le jeu.
    /// </summary>
    public class StubDalamudProxy : DispatchProxy
    {
        /// <inheritdoc/>
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == "get_ConfigDirectory")
                return new DirectoryInfo(Path.Combine(Path.GetTempPath(), "scenelog-tests"));

            var returnType = targetMethod?.ReturnType ?? typeof(void);
            if (returnType == typeof(void))
                return null;
            return returnType.IsValueType ? Activator.CreateInstance(returnType) : null;
        }
    }

    [Fact]
    public void MakeExportViewModel_RetourneDeuxInstancesDifferentes()
    {
        var pluginInterface = DispatchProxy.Create<IDalamudPluginInterface, StubDalamudProxy>();

        // Les autres services Dalamud ne sont pas utilisés par MakeExportViewModel :
        // le conteneur se contente de les stocker.
        var container = new MainDiContainer(
            pluginInterface,
            null!, null!, null!, null!, null!, null!, null!, null!, null!,
            new Configuration());
        try
        {
            var vm1 = container.MakeExportViewModel(Guid.NewGuid(), "Scène A");
            var vm2 = container.MakeExportViewModel(Guid.NewGuid(), "Scène B");

            vm1.Should().NotBeNull();
            vm2.Should().NotBeNull();
            vm1.Should().NotBeSameAs(vm2, "une NOUVELLE instance à chaque appel (pas de ??= ici)");
        }
        finally
        {
            // Le writer lance sa boucle d'écriture dans son constructeur.
            container.MakeWriter().Dispose();
        }
    }

    [Fact]
    public void MakeSceneViewModel_RetourneDeuxInstancesDifferentes()
    {
        var pluginInterface = DispatchProxy.Create<IDalamudPluginInterface, StubDalamudProxy>();
        var container = new MainDiContainer(
            pluginInterface,
            null!, null!, null!, null!, null!, null!, null!, null!, null!,
            new Configuration());
        try
        {
            var vm1 = container.MakeSceneViewModel(Guid.NewGuid(), "Scène A");
            var vm2 = container.MakeSceneViewModel(Guid.NewGuid(), "Scène B");

            vm1.Should().NotBeNull();
            vm2.Should().NotBeNull();
            vm1.Should().NotBeSameAs(vm2, "une NOUVELLE instance à chaque appel (pas de ??= ici)");
            vm1.Dispose();
            vm2.Dispose();
        }
        finally
        {
            container.MakeWriter().Dispose();
        }
    }

    [Fact]
    public void FactoriesUniques_RetourneLaMemeInstance()
    {
        var pluginInterface = DispatchProxy.Create<IDalamudPluginInterface, StubDalamudProxy>();
        var clientState = DispatchProxy.Create<IClientState, StubDalamudProxy>();
        var container = new MainDiContainer(
            pluginInterface,
            null!, null!, clientState, null!, null!, null!, null!, null!, null!,
            new Configuration());
        try
        {
            container.MakeLibraryStore().Should().BeSameAs(container.MakeLibraryStore());
            container.MakeParticipantsViewModel().Should().BeSameAs(container.MakeParticipantsViewModel());

            var recording = container.MakeRecordingViewModel();
            recording.Should().BeSameAs(container.MakeRecordingViewModel());

            typeof(IDisposable).IsAssignableFrom(typeof(LibraryStore)).Should().BeFalse();
            typeof(IDisposable).IsAssignableFrom(typeof(ParticipantsViewModel)).Should().BeFalse();
            typeof(IDisposable).IsAssignableFrom(typeof(RecordingViewModel)).Should().BeTrue();

            recording.Dispose();
            container.MakeGameContext().Dispose();
        }
        finally
        {
            container.MakeWriter().Dispose();
        }
    }
}
