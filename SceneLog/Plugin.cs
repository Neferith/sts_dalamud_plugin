using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using SceneLog.Chat;
using SceneLog.Resources;
using SceneLog.Windows;

namespace SceneLog;

/// <summary>
/// Point d'entrée du plugin SceneLog. Enregistre des scènes RP depuis le chat,
/// les nettoie et les exporte. 100 % local.
/// </summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string CmdMain = "/scenelog";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly WindowSystem _windowSystem = new("SceneLog");
    private readonly MainWindow _mainWindow;
    private readonly ChatProbeService _probeService;

    /// <summary>Initialise le plugin : fenêtre, commande, sonde et branchements UI.</summary>
    public Plugin()
    {
        _probeService = new ChatProbeService(ChatGui, PlayerState, Log);

        _mainWindow = new MainWindow(_probeService);
        _windowSystem.AddWindow(_mainWindow);

        CommandManager.AddHandler(CmdMain, new CommandInfo(OnCommand)
        {
            HelpMessage = Strings.CommandHelp,
        });

        PluginInterface.UiBuilder.Draw += DrawUi;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= DrawUi;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;

        _probeService.Dispose();
        CommandManager.RemoveHandler(CmdMain);
        _windowSystem.RemoveAllWindows();
    }

    private void OnCommand(string command, string args)
    {
        switch (args.Trim().ToLowerInvariant())
        {
            case "probe":
                _probeService.Toggle();
                break;
            default:
                ToggleMainUi();
                break;
        }
    }

    private void DrawUi() => _windowSystem.Draw();

    private void ToggleMainUi() => _mainWindow.Toggle();
}
