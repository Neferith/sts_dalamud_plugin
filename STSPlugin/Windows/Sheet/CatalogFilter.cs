using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Sheet;

/// <summary>Titre d'une liste à ajouter, avec sa recherche et sa catégorie.</summary>
/// <typeparam name="TCategory">Type des catégories.</typeparam>
/// <param name="categories">Catégories proposées, la première étant choisie au départ.</param>
internal sealed class CatalogFilter<TCategory>(IReadOnlyList<(TCategory? Value, string Label)> categories)
    where TCategory : struct, Enum
{
    private const float SearchWidth = 180f;
    private const float CategoryWidth = 170f;
    private const int QueryMaxLength = 64;

    private string _query = string.Empty;
    private TCategory? _category;

    /// <summary>Recherche saisie.</summary>
    internal string Query => _query;

    /// <summary>Catégorie choisie, ou null pour toutes.</summary>
    internal TCategory? Category => _category;

    /// <summary>Dessine le titre et les deux champs sur une ligne.</summary>
    /// <param name="widgets">Composants graphiques.</param>
    /// <param name="title">Titre.</param>
    internal void Draw(Widgets widgets, string title)
    {
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        var searchWidth = UiTheme.Scale(SearchWidth);
        var categoryWidth = UiTheme.Scale(CategoryWidth);

        widgets.RowText(title, UiColors.LabelText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(right - categoryWidth - ImGui.GetStyle().ItemSpacing.X - searchWidth);
        widgets.TextField("query", ref _query, "Chercher", searchWidth, QueryMaxLength);
        ImGui.SameLine();
        widgets.Select("category", CurrentLabel(), categoryWidth, categories, ref _category);
        SheetSection.EndTitle();
    }

    private string CurrentLabel()
    {
        foreach (var (value, label) in categories)
        {
            if (EqualityComparer<TCategory?>.Default.Equals(value, _category))
                return label;
        }

        return string.Empty;
    }
}
