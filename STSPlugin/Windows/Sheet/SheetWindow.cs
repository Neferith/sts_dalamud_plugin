using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Sheet;

/// <summary>Fiche d'un personnage. Elle est relue dans le store à chaque image, donc toujours à jour.</summary>
public sealed class SheetWindow : StsWindow
{
    private const int OverviewIndex = 0;
    private const int TraitsIndex = 1;
    private const int AbilitiesIndex = 2;
    private const int InventoryIndex = 3;

    private static readonly string[] TabLabels = ["Aperçu", "Traits", "Compétences", "Inventaire"];

    private readonly Plugin _plugin;
    private readonly Guid _characterId;
    private readonly SheetHeader _header;
    private readonly OverviewTab _overview;
    private readonly TraitsTab _traits;
    private readonly AbilitiesTab _abilities;
    private readonly InventoryTab _inventory;

    // Présent pendant la modification. Fermer la fenêtre le garde.
    private CharacterDraft? _draft;
    private int _activeTab = OverviewIndex;

    /// <summary>Crée la fiche.</summary>
    /// <param name="plugin">Plugin qui porte les fiches et leurs opérations.</param>
    /// <param name="characterId">Identifiant du personnage.</param>
    public SheetWindow(Plugin plugin, Guid characterId)
        : base($"Fiche STS###sheet_{characterId}")
    {
        _plugin = plugin;
        _characterId = characterId;
        _header = new SheetHeader(plugin);
        _overview = new OverviewTab(plugin);
        _traits = new TraitsTab(plugin);
        _abilities = new AbilitiesTab(plugin);
        _inventory = new InventoryTab(plugin);

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(560, 420),
            MaximumSize = new Vector2(1000, 1400),
        };
        Size = new Vector2(640, 780);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    /// <summary>Passe à l'onglet Inventaire.</summary>
    internal void ShowInventory() => _activeTab = InventoryIndex;

    /// <inheritdoc/>
    protected override void DrawContent()
    {
        var character = _plugin.CharacterStore.All.FirstOrDefault(c => c.Id == _characterId);
        if (character is null)
        {
            IsOpen = false;
            return;
        }

        // L'identifiant après ### ne change pas : la fenêtre garde sa place après un renommage.
        WindowName = $"{character.Name} — Fiche STS###sheet_{_characterId}";
        _draft?.Refresh(character);

        if (_header.Draw(character, _draft))
            _draft = _draft is null ? new CharacterDraft(character) : null;
        _plugin.Widgets.TabBar("sheet_tabs", TabLabels, ref _activeTab);
        ImGui.Spacing();

        // Un défilement par onglet.
        ImGui.BeginChild($"content_{_activeTab}");
        try
        {
            DrawTab(character);
        }
        finally
        {
            ImGui.EndChild();
        }

        _overview.DrawPopups(character);
        _inventory.DrawPopups(character);
    }

    private void DrawTab(Character character)
    {
        var isEditing = _draft is not null;
        switch (_activeTab)
        {
            case OverviewIndex:
                _overview.Draw(character, _draft);
                break;
            case TraitsIndex:
                _traits.Draw(character, isEditing);
                break;
            case AbilitiesIndex:
                _abilities.Draw(character, isEditing);
                break;
            case InventoryIndex:
                _inventory.Draw(character, isEditing);
                break;
        }
    }
}
