using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using System;
using System.Numerics;
using STSPlugin.Windows.Main;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows;

public class MainWindow : StsWindow, IDisposable
{
    private readonly Plugin plugin;
    private readonly DiceTab diceTab;
    private readonly CombatTab combatTab;
    private readonly HistoryTab historyTab;
    private readonly CharactersTab charactersTab;

    private static readonly string[] TabLabels = ["Dés", "Combat", "Historique", "Personnages"];
    private const int DiceTabIndex = 0;
    private const int CombatTabIndex = 1;
    private const int HistoryTabIndex = 2;
    private const int CharactersTabIndex = 3;

    private int _activeTab = DiceTabIndex;

    public MainWindow(Plugin plugin)
        : base("STS — Système Très Simple##sts_main_window")
    {
        this.plugin = plugin;
        diceTab = new DiceTab(plugin, () => _activeTab = CharactersTabIndex);
        combatTab = new CombatTab(plugin);
        historyTab = new HistoryTab(plugin);
        charactersTab = new CharactersTab(plugin);
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 480),
            MaximumSize = new Vector2(800, 1400),
        };
        Size = new Vector2(480, 800);
        SizeCondition = ImGuiCond.FirstUseEver;

        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.ThLarge,
            IconOffset = new Vector2(2f, 1f),
            ShowTooltip = () => ImGui.SetTooltip("Barre de raccourcis"),
            Click = _ => plugin.ToggleQuickbar(),
        });
        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.Cog,
            IconOffset = new Vector2(2f, 1f),
            ShowTooltip = () => ImGui.SetTooltip("Réglages"),
            Click = _ => plugin.ToggleConfigUi(),
        });
    }

    public void Dispose() { }

    protected override void DrawContent()
    {
        plugin.Widgets.TabBar("main_tabs", TabLabels, ref _activeTab);
        ImGui.Spacing();

        switch (_activeTab)
        {
            case DiceTabIndex:
                diceTab.Draw();
                break;
            case CombatTabIndex:
                combatTab.Draw();
                break;
            case HistoryTabIndex:
                historyTab.Draw();
                break;
            case CharactersTabIndex:
                charactersTab.Draw();
                break;
        }

        diceTab.DrawPopups();
        charactersTab.DrawPopups();
    }
}
