using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Sts.Domain;
using Sts.Domain.Character;
using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using STSPlugin.Windows.Main;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows;

public class MainWindow : StsWindow, IDisposable
{
    private readonly Plugin plugin;
    private readonly DiceTab diceTab;
    private readonly HistoryTab historyTab;

    private static readonly string[] TabLabels = ["Dés", "Historique", "Personnages"];
    private const int DiceTabIndex = 0;
    private const int HistoryTabIndex = 1;
    private const int CharactersTabIndex = 2;

    private static readonly Vector4 ColSuccess = new(0.06f, 0.43f, 0.34f, 1f);
    private static readonly Vector4 ColDanger = new(0.64f, 0.17f, 0.17f, 1f);
    private static readonly Vector4 ColMuted = new(0.60f, 0.60f, 0.58f, 1f);
    private static readonly Vector4 ColInfo = new(0.09f, 0.37f, 0.65f, 1f);
    private static readonly Vector4 ColWarn = new(0.52f, 0.31f, 0.04f, 1f);

    // ── État UI ────────────────────────────────────────────────────────────────
    private int _activeTab = DiceTabIndex;
    private string _newCharName = string.Empty;
    private Guid? _selectedId = null;
    private string? _createError = null;
    private bool _isSyncing = false;

    public MainWindow(Plugin plugin)
        : base("STS — Système Très Simple##sts_main_window")
    {
        this.plugin = plugin;
        diceTab = new DiceTab(plugin, () => _activeTab = CharactersTabIndex);
        historyTab = new HistoryTab(plugin);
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
            case HistoryTabIndex:
                historyTab.Draw();
                break;
            case CharactersTabIndex:
                DrawCharacterTab();
                break;
        }

        diceTab.DrawPopups();
    }

    // ================================================================== Onglet Personnages

    private void DrawCharacterTab()
    {
        // Lecture directe depuis le store — zéro appel réseau
        var characters = plugin.CharacterStore.All;
        var activeId = plugin.CharacterStore.Active?.Id;
        var isConnected = plugin.AuthState.IsAuthenticated;

        // ---- Header ----
        ImGui.TextColored(ColMuted, "PERSONNAGES");
        ImGui.Separator();
        ImGui.Spacing();

        // ---- Barre d'état + bouton Sync ----
        if (isConnected)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, ColSuccess);
            ImGui.Text("●");
            ImGui.PopStyleColor();
            ImGui.SameLine();
            ImGui.TextColored(ColMuted, plugin.AuthState.Username);
            ImGui.SameLine();
        }

        var syncLabel = _isSyncing ? "…##sync" : "↺ Sync##sync";
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.3f, 0.3f, 0.3f, 0.20f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.3f, 0.3f, 0.3f, 0.35f));
        if (ImGui.Button(syncLabel) && !_isSyncing)
        {
            _isSyncing = true;
            _ = Task.Run(async () =>
            {
                try { await plugin.GetAllCharacters.ExecuteAsync(); }
                finally { _isSyncing = false; }
            });
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(isConnected ? "Synchroniser depuis l'API" : "Rafraîchir les fiches locales");
        ImGui.PopStyleColor(2);

        ImGui.Spacing();

        // ---- Liste ----
        if (characters.Count == 0)
        {
            ImGui.TextColored(ColMuted, "Aucun personnage. Créez-en un ci-dessous.");
            ImGui.Spacing();
        }
        else
        {
            foreach (var character in characters)
            {
                var isActive = character.Id == activeId;
                var isSelected = character.Id == _selectedId;

                if (isActive) { ImGui.PushStyleColor(ImGuiCol.Text, ColSuccess); ImGui.Text("●"); ImGui.PopStyleColor(); }
                else ImGui.TextColored(ColMuted, "○");
                ImGui.SameLine();

                if (ImGui.Selectable($"{character.Name}  [{Rank.Get(character.RankKey).Label}]##{character.Id}", isSelected))
                    _selectedId = isSelected ? null : character.Id;

                if (ImGui.IsItemHovered() && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
                {
                    plugin.SetActiveCharacter.Execute(character);
                    _selectedId = character.Id;
                }
            }
        }

        ImGui.Spacing();

        // ---- Actions sur la sélection ----
        if (_selectedId is { } selectedId && characters.Any(c => c.Id == selectedId))
        {
            var selected = characters.First(c => c.Id == selectedId);
            var isActive = selected.Id == activeId;

            ImGui.Separator();
            ImGui.Spacing();
            ImGui.TextColored(ColMuted, $"Sélectionné : {selected.Name}");
            ImGui.Spacing();

            var avail = ImGui.GetContentRegionAvail().X;

            if (!isActive)
            {
                ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.09f, 0.37f, 0.65f, 0.25f));
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.09f, 0.37f, 0.65f, 0.40f));
                ImGui.PushStyleColor(ImGuiCol.Text, ColInfo);
                if (ImGui.Button("Activer ce personnage##activate", new Vector2(avail, 0)))
                    plugin.SetActiveCharacter.Execute(selected);
                ImGui.PopStyleColor(3);
            }
            else
            {
                ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.52f, 0.31f, 0.04f, 0.20f));
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.52f, 0.31f, 0.04f, 0.35f));
                ImGui.PushStyleColor(ImGuiCol.Text, ColWarn);
                if (ImGui.Button("Désactiver##deactivate", new Vector2(avail, 0)))
                    plugin.SetActiveCharacter.Execute(null);
                ImGui.PopStyleColor(3);
            }

            ImGui.Spacing();

            if (ImGui.Button("Ouvrir la fiche##open_char", new Vector2(avail, 0)))
                plugin.OpenCharacterWindow(selected);

            ImGui.Spacing();

            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.64f, 0.17f, 0.17f, 0.20f));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.64f, 0.17f, 0.17f, 0.40f));
            ImGui.PushStyleColor(ImGuiCol.Text, ColDanger);
            if (ImGui.Button($"Supprimer {selected.Name}##delete", new Vector2(avail, 0)))
            {
                _ = Task.Run(async () =>
                {
                    await plugin.DeleteCharacter.ExecuteAsync(selectedId);
                    if (plugin.Configuration.ActiveCharacterId == selectedId)
                        plugin.SetActiveCharacter.Execute(null);
                    await plugin.GetAllCharacters.ExecuteAsync(); // resync store
                });
                _selectedId = null;
            }
            ImGui.PopStyleColor(3);
            ImGui.Spacing();
        }

        // ---- Créer un nouveau personnage ----
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextColored(ColMuted, "NOUVEAU PERSONNAGE");
        ImGui.Spacing();

        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 90);
        ImGui.InputText("##newname", ref _newCharName, 64);
        ImGui.SameLine();

        var canCreate = !string.IsNullOrWhiteSpace(_newCharName);
        if (!canCreate) { ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.3f, 0.3f, 0.3f, 0.3f)); ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.3f, 0.3f, 0.3f, 0.3f)); }

        var nameToCreate = _newCharName;
        if (ImGui.Button("Créer##create") && canCreate)
        {
            _newCharName = string.Empty;
            _createError = null;
            _ = Task.Run(async () =>
            {
                try
                {
                    var result = await plugin.CreateCharacter.ExecuteAsync(nameToCreate, RankKey.Novice, null, Sts.Domain.User.UserRole.Member);
                    if (result.Error == CreateCharacterError.LimitReached)
                    {
                        _createError = "Limite de fiches atteinte.";
                    }
                    else if (result.Error is null && result.Character is not null)
                    {
                        _selectedId = result.Character.Id;
                    }
                    await plugin.GetAllCharacters.ExecuteAsync(); // resync store
                }
                catch (Exception ex)
                {
                    _createError = ex.Message;
                    Plugin.Log.Error(ex, "[STS] Erreur lors de la création du personnage");
                }
            });
        }

        if (!string.IsNullOrEmpty(_createError))
        {
            ImGui.Spacing();
            ImGui.TextColored(ColDanger, _createError);
        }

        if (!canCreate) ImGui.PopStyleColor(2);
    }
}
