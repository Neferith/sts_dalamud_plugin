using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;
using STSPlugin.Presentation;
using STSPlugin.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace STSPlugin.Windows.Ui;

/// <summary>Définit le style d'un bouton dessiné par <see cref="Widgets"/>.</summary>
public enum ButtonKind
{
    /// <summary>Bouton normal du thème.</summary>
    Normal,

    /// <summary>Bouton principal ou choix actif.</summary>
    Primary,

    /// <summary>Bouton discret au fond transparent.</summary>
    Ghost,

    /// <summary>Bouton destructeur.</summary>
    Destructive,

    /// <summary>Bouton discret, au texte en couleur d'erreur, qui mène à une confirmation.</summary>
    GhostDestructive,
}

/// <summary>Fournit les composants graphiques STS et possède la police des dés.</summary>
public sealed class Widgets : IDisposable
{
    private const float DotSize = 10f;
    private const float GaugeSegmentWidth = 14f;
    private const float GaugeSpacing = 4f;
    private const float TooltipWidth = 400f;

    private readonly IUiBuilder _uiBuilder;
    private readonly IFontHandle _diceFont;

    /// <summary>Crée les composants et la police dédiée des chiffres, une seule fois.</summary>
    /// <param name="uiBuilder">Service Dalamud qui possède l'atlas de polices.</param>
    public Widgets(IUiBuilder uiBuilder)
    {
        ArgumentNullException.ThrowIfNull(uiBuilder);
        _uiBuilder = uiBuilder;
        _diceFont = uiBuilder.FontAtlas.NewDelegateFontHandle(
            e => e.OnPreBuild(tk => tk.AddDalamudDefaultFont(-1.75f)));
    }

    /// <summary>Dessine un bouton et supprime tout clic lorsqu'il est désactivé.</summary>
    /// <param name="label">Libellé et identifiant ImGui du bouton.</param>
    /// <param name="kind">Style du bouton.</param>
    /// <param name="size">Taille ImGui, ou zéro pour une largeur automatique et 32 px de haut.</param>
    /// <param name="enabled">Indique si le bouton accepte les clics.</param>
    /// <param name="disabledReason">Raison affichée en infobulle lorsque le bouton est désactivé.</param>
    /// <returns>Vrai uniquement si le bouton activé a été cliqué.</returns>
    public bool Button(
        string label,
        ButtonKind kind = ButtonKind.Normal,
        Vector2 size = default,
        bool enabled = true,
        string? disabledReason = null)
    {
        var colors = 0;
        var vars = 0;
        bool clicked;
        try
        {
            if (!enabled)
            {
                ImGui.PushStyleColor(ImGuiCol.Button, UiColors.DisabledButton); colors++;
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.DisabledButton); colors++;
                ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.DisabledButton); colors++;
                ImGui.PushStyleColor(ImGuiCol.Text, UiColors.MutedText); colors++;
            }
            else
            {
                switch (kind)
                {
                    case ButtonKind.Primary:
                        ImGui.PushStyleColor(ImGuiCol.Button, UiColors.PrimaryButton); colors++;
                        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.PrimaryButtonHovered); colors++;
                        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.PrimaryButtonActive); colors++;
                        ImGui.PushStyleColor(ImGuiCol.Text, UiColors.White); colors++;
                        break;
                    case ButtonKind.Ghost:
                    case ButtonKind.GhostDestructive:
                        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero); colors++;
                        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.ButtonHovered); colors++;
                        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.ButtonActive); colors++;
                        ImGui.PushStyleColor(
                            ImGuiCol.Text,
                            kind == ButtonKind.Ghost ? UiColors.LabelText : UiColors.Error); colors++;
                        break;
                    case ButtonKind.Destructive:
                        ImGui.PushStyleColor(ImGuiCol.Button, UiColors.DestructiveButton); colors++;
                        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.DestructiveButtonHovered); colors++;
                        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.DestructiveButtonActive); colors++;
                        ImGui.PushStyleColor(ImGuiCol.Text, UiColors.White); colors++;
                        break;
                }
            }

            var actualSize = size == Vector2.Zero ? new Vector2(0f, Scale(32f)) : size;
            // Même ligne de base que RowText : sinon la ligne grandit de quelques pixels.
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, CenteredFramePadding(actualSize.Y)); vars++;
            clicked = ImGui.Button(label, actualSize);
        }
        finally
        {
            if (vars > 0)
                ImGui.PopStyleVar(vars);
            if (colors > 0)
                ImGui.PopStyleColor(colors);
        }

        if (!enabled && !string.IsNullOrEmpty(disabledReason) && ImGui.IsItemHovered())
            Tooltip(disabledReason);

        return enabled && clicked;
    }

    /// <summary>Dessine un onglet transparent avec un trait accent sous l'onglet actif.</summary>
    /// <param name="id">Identifiant stable de l'onglet.</param>
    /// <param name="label">Libellé affiché.</param>
    /// <param name="active">Indique si l'onglet est actif.</param>
    /// <returns>Vrai si l'onglet a été cliqué.</returns>
    public bool Tab(string id, string label, bool active)
    {
        ImGui.PushID(id);
        try
        {
            var size = new Vector2(ImGui.CalcTextSize(label).X + Scale(28f), Scale(36f));
            var colors = 0;
            bool clicked;
            try
            {
                ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero); colors++;
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiColors.ButtonHovered); colors++;
                ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiColors.ButtonActive); colors++;
                ImGui.PushStyleColor(ImGuiCol.Text, active ? UiColors.White : UiColors.LabelText); colors++;
                clicked = ImGui.Button(label, size);
            }
            finally
            {
                if (colors > 0)
                    ImGui.PopStyleColor(colors);
            }

            if (active)
            {
                var min = ImGui.GetItemRectMin();
                var max = ImGui.GetItemRectMax();
                ImGui.GetWindowDrawList().AddRectFilled(
                    new Vector2(min.X, max.Y - Scale(3f)),
                    max,
                    ImGui.GetColorU32(UiColors.Accent));
            }

            return clicked;
        }
        finally
        {
            ImGui.PopID();
        }
    }

    /// <summary>Dessine une rangée d'onglets soulignée sur toute la largeur.</summary>
    /// <param name="id">Identifiant stable de la rangée.</param>
    /// <param name="labels">Libellés des onglets.</param>
    /// <param name="selected">Index de l'onglet actif, mis à jour par référence.</param>
    /// <returns>Vrai si l'onglet actif a changé.</returns>
    public bool TabBar(string id, IReadOnlyList<string> labels, ref int selected)
    {
        ArgumentNullException.ThrowIfNull(labels);

        var previous = selected;
        var start = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        ImGui.PushID(id);
        try
        {
            for (var i = 0; i < labels.Count; i++)
            {
                if (i > 0)
                    ImGui.SameLine(0f, 0f);
                if (Tab(i.ToString(CultureInfo.InvariantCulture), labels[i], i == previous))
                    selected = i;
            }
        }
        finally
        {
            ImGui.PopID();
        }

        var bottom = start.Y + Scale(36f);
        ImGui.GetWindowDrawList().AddLine(
            new Vector2(start.X, bottom),
            new Vector2(start.X + width, bottom),
            ImGui.GetColorU32(UiColors.Border));
        return previous != selected;
    }

    /// <summary>Calcule la largeur d'un bouton selon son libellé.</summary>
    /// <param name="label">Libellé du bouton.</param>
    /// <returns>La largeur du libellé et de ses marges.</returns>
    public static float ButtonWidth(string label)
        => ImGui.CalcTextSize(label).X + 2f * ImGui.GetStyle().FramePadding.X;

    /// <summary>Dessine un bouton au texte aligné à gauche, coupé avec infobulle s'il est trop long.</summary>
    /// <param name="id">Identifiant stable du bouton.</param>
    /// <param name="label">Libellé complet.</param>
    /// <param name="width">Largeur du bouton.</param>
    /// <param name="enabled">Indique si le bouton accepte les clics.</param>
    /// <param name="disabledReason">Raison affichée en infobulle lorsque le bouton est désactivé.</param>
    /// <returns>Vrai uniquement si le bouton activé a été cliqué.</returns>
    public bool ListButton(string id, string label, float width, bool enabled, string? disabledReason = null)
    {
        ArgumentNullException.ThrowIfNull(label);

        ImGui.PushID(id);
        ImGui.PushStyleVar(ImGuiStyleVar.ButtonTextAlign, new Vector2(0f, 0.5f));
        try
        {
            var textWidth = Math.Max(0f, width - 2f * ImGui.GetStyle().FramePadding.X);
            var visible = TextTruncator.Truncate(label, textWidth, text => ImGui.CalcTextSize(text).X);
            var clicked = Button(
                visible + "##button",
                size: new Vector2(width, Scale(32f)),
                enabled: enabled,
                disabledReason: disabledReason);
            if (enabled && visible != label && ImGui.IsItemHovered())
                Tooltip(label);
            return clicked;
        }
        finally
        {
            ImGui.PopStyleVar();
            ImGui.PopID();
        }
    }

    /// <summary>Dessine un bouton avec son libellé à gauche et une précision en couleur à droite.</summary>
    /// <param name="id">Identifiant stable du bouton.</param>
    /// <param name="label">Libellé.</param>
    /// <param name="hint">Précision, ou vide.</param>
    /// <param name="hintColor">Couleur de la précision. Sur un bouton principal, elle reste blanche.</param>
    /// <param name="size">Taille du bouton, déjà mise à l'échelle.</param>
    /// <param name="kind">Style du bouton.</param>
    /// <param name="enabled">Indique si le bouton accepte les clics.</param>
    /// <param name="disabledReason">Raison affichée en infobulle lorsque le bouton est désactivé.</param>
    /// <returns>Vrai uniquement si le bouton activé a été cliqué.</returns>
    public bool HintButton(
        int id,
        string label,
        string hint,
        Vector4 hintColor,
        Vector2 size,
        ButtonKind kind,
        bool enabled,
        string? disabledReason = null)
    {
        ImGui.PushID(id);
        try
        {
            var position = ImGui.GetCursorScreenPos();
            var clicked = Button("##button", kind, size, enabled, disabledReason);

            var padding = ImGui.GetStyle().FramePadding.X;
            var isPrimary = kind == ButtonKind.Primary;
            var labelColor = !enabled ? UiColors.MutedText : isPrimary ? UiColors.White : UiColors.Text;
            var labelOffset = WidgetMetrics.CenteredOffset(size, ImGui.CalcTextSize(label));
            var hintSize = ImGui.CalcTextSize(hint);
            var drawList = ImGui.GetWindowDrawList();
            drawList.AddText(position + new Vector2(padding, labelOffset.Y), ImGui.GetColorU32(labelColor), label);
            drawList.AddText(
                position + new Vector2(size.X - padding - hintSize.X, labelOffset.Y),
                ImGui.GetColorU32(!enabled || isPrimary ? labelColor : hintColor),
                hint);
            return clicked;
        }
        finally
        {
            ImGui.PopID();
        }
    }

    /// <summary>Écrit un texte sur une ligne, coupé avec le texte complet en infobulle.</summary>
    /// <param name="text">Texte complet.</param>
    /// <param name="color">Couleur du texte.</param>
    /// <param name="maxWidth">Largeur maximale.</param>
    public void SingleLineText(string text, Vector4 color, float maxWidth)
    {
        ArgumentNullException.ThrowIfNull(text);

        var visible = TextTruncator.Truncate(text, Math.Max(0f, maxWidth), value => ImGui.CalcTextSize(value).X);
        ColoredText(visible, color);
        if (visible != text && ImGui.IsItemHovered())
            Tooltip(text);
    }

    /// <summary>Écrit un texte coloré sans interpréter son contenu.</summary>
    /// <param name="text">Texte affiché.</param>
    /// <param name="color">Couleur du texte.</param>
    public void ColoredText(string text, Vector4 color)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        try
        {
            ImGui.TextUnformatted(text);
        }
        finally
        {
            ImGui.PopStyleColor();
        }
    }

    /// <summary>Écrit un texte centré sur la hauteur de sa ligne.</summary>
    /// <param name="text">Texte affiché.</param>
    /// <param name="color">Couleur du texte.</param>
    /// <param name="maxWidth">Largeur maximale, au-delà de laquelle le texte est coupé avec une infobulle.</param>
    /// <param name="rowHeight">Hauteur de la ligne avant mise à l'échelle, celle d'un bouton par défaut.</param>
    public void RowText(string text, Vector4 color, float maxWidth = float.MaxValue, float rowHeight = 32f)
    {
        AlignRow(rowHeight);
        SingleLineText(text, color, maxWidth);
    }

    /// <summary>Centre les prochains textes sur la hauteur de leur ligne.</summary>
    /// <param name="rowHeight">Hauteur de la ligne avant mise à l'échelle, celle d'un bouton par défaut.</param>
    public void AlignRow(float rowHeight = 32f)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, CenteredFramePadding(Scale(rowHeight)));
        try
        {
            ImGui.AlignTextToFramePadding();
        }
        finally
        {
            ImGui.PopStyleVar();
        }
    }

    /// <summary>Écrit le libellé d'une ligne, puis place le curseur pour son champ.</summary>
    /// <param name="label">Libellé.</param>
    /// <param name="width">Largeur réservée au libellé, avant mise à l'échelle.</param>
    public void RowLabel(string label, float width)
    {
        var x = ImGui.GetCursorPosX();
        RowText(label, UiColors.LabelText);
        ImGui.SameLine();
        ImGui.SetCursorPosX(x + Scale(width));
    }

    /// <summary>Dessine un point d'état, puis place le curseur pour son libellé.</summary>
    /// <param name="color">Couleur du point.</param>
    public void StatusDot(Vector4 color)
    {
        var size = Scale(new Vector2(DotSize, 32f));
        var center = ImGui.GetCursorScreenPos() + size / 2f;
        ImGui.Dummy(size);
        ImGui.GetWindowDrawList().AddCircleFilled(center, size.X / 2f, ImGui.GetColorU32(color));
        ImGui.SameLine();
    }

    /// <summary>Calcule la largeur d'un point d'état et de son libellé.</summary>
    /// <param name="label">Libellé de l'état.</param>
    /// <returns>La largeur totale.</returns>
    public static float StatusWidth(string label)
        => WidgetLayout.ChoiceWidth(Scale(DotSize), ImGui.CalcTextSize(label).X, ImGui.GetStyle().ItemSpacing.X);

    /// <summary>Dessine une carte sans défilement, avec ses marges.</summary>
    /// <param name="id">Identifiant stable de la carte.</param>
    /// <param name="height">Hauteur de la carte, déjà mise à l'échelle.</param>
    /// <param name="drawContent">Dessin du contenu.</param>
    /// <param name="background">Fond de la carte, ou null pour celui du thème.</param>
    public void Card(string id, float height, Action drawContent, Vector4? background = null)
    {
        ArgumentNullException.ThrowIfNull(drawContent);

        ImGui.PushStyleColor(ImGuiCol.ChildBg, background ?? UiColors.CardBackground);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Scale(new Vector2(12f, 12f)));
        try
        {
            ImGui.BeginChild(
                id,
                new Vector2(0f, height),
                false,
                ImGuiWindowFlags.AlwaysUseWindowPadding
                    | ImGuiWindowFlags.NoScrollbar
                    | ImGuiWindowFlags.NoScrollWithMouse);
            try
            {
                drawContent();
            }
            finally
            {
                ImGui.EndChild();
            }
        }
        finally
        {
            ImGui.PopStyleVar();
            ImGui.PopStyleColor();
        }
    }

    /// <summary>Dessine un texte discret dans un cadre à sa hauteur.</summary>
    /// <param name="id">Identifiant stable du cadre.</param>
    /// <param name="text">Texte affiché, avec retour à la ligne.</param>
    public void Note(string id, string text)
    {
        var width = ImGui.GetContentRegionAvail().X - Scale(24f);
        var height = ImGui.CalcTextSize(text, false, width).Y + Scale(24f);
        Card(id, height, () => WrappedText(text, UiColors.MutedText, width), UiColors.FieldBackground);
    }

    /// <summary>Dessine un champ de texte bordé, de la hauteur d'un bouton.</summary>
    /// <param name="id">Identifiant stable du champ.</param>
    /// <param name="value">Texte saisi, mis à jour par référence.</param>
    /// <param name="hint">Aide affichée dans le champ vide.</param>
    /// <param name="width">Largeur du champ.</param>
    /// <param name="maxLength">Taille maximale de la saisie, en octets : un accent en prend deux.</param>
    /// <param name="isPassword">Indique si la saisie est masquée.</param>
    /// <returns>Vrai si le texte a changé.</returns>
    public bool TextField(
        string id,
        ref string value,
        string hint,
        float width,
        int maxLength,
        bool isPassword = false)
    {
        PushFieldStyle();
        try
        {
            ImGui.SetNextItemWidth(width);
            return ImGui.InputTextWithHint("##" + id, hint, ref value, TextCapacity.For(value, maxLength),
                isPassword ? ImGuiInputTextFlags.Password : ImGuiInputTextFlags.None);
        }
        finally
        {
            PopFieldStyle();
        }
    }

    /// <summary>Dessine un champ de texte bordé sur plusieurs lignes.</summary>
    /// <param name="id">Identifiant stable du champ.</param>
    /// <param name="value">Texte saisi, mis à jour par référence.</param>
    /// <param name="size">Taille du champ, déjà mise à l'échelle.</param>
    /// <param name="maxLength">Taille maximale de la saisie, en octets : un accent en prend deux.</param>
    /// <returns>Vrai si le texte a changé.</returns>
    public bool TextArea(string id, ref string value, Vector2 size, int maxLength)
    {
        PushFieldStyle();
        try
        {
            return ImGui.InputTextMultiline("##" + id, ref value, TextCapacity.For(value, maxLength), size);
        }
        finally
        {
            PopFieldStyle();
        }
    }

    /// <summary>Dessine une liste déroulante à choix unique.</summary>
    /// <typeparam name="T">Type des valeurs.</typeparam>
    /// <param name="id">Identifiant stable de la liste.</param>
    /// <param name="preview">Choix affiché quand la liste est fermée.</param>
    /// <param name="width">Largeur du champ.</param>
    /// <param name="options">Valeurs et libellés, lus seulement quand la liste est ouverte.</param>
    /// <param name="selected">Valeur choisie, mise à jour par référence.</param>
    /// <param name="getTooltip">Infobulle d'un choix, ou null si les libellés suffisent.</param>
    /// <returns>Vrai si un choix a été cliqué.</returns>
    public bool Select<T>(
        string id,
        string preview,
        float width,
        IEnumerable<(T Value, string Label)> options,
        ref T selected,
        Func<T, string?>? getTooltip = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        var current = selected;
        var clicked = false;
        Dropdown(id, preview, width, () =>
        {
            var index = 0;
            foreach (var (value, label) in options)
            {
                ImGui.PushID(index++);
                try
                {
                    if (ImGui.Selectable(label, EqualityComparer<T>.Default.Equals(value, current)))
                    {
                        current = value;
                        clicked = true;
                    }

                    if (ImGui.IsItemHovered() && getTooltip?.Invoke(value) is { Length: > 0 } tooltip)
                        Tooltip(tooltip);
                }
                finally
                {
                    ImGui.PopID();
                }
            }
        });

        selected = current;
        return clicked;
    }

    /// <summary>Dessine une liste déroulante qui reste ouverte pendant les choix.</summary>
    /// <param name="id">Identifiant stable de la liste.</param>
    /// <param name="preview">Résumé affiché quand la liste est fermée.</param>
    /// <param name="width">Largeur du champ.</param>
    /// <param name="drawOptions">Dessin des choix.</param>
    public void Dropdown(string id, string preview, float width, Action drawOptions)
    {
        ArgumentNullException.ThrowIfNull(drawOptions);

        bool isOpen;
        PushFieldStyle();
        try
        {
            ImGui.SetNextItemWidth(width);
            isOpen = ImGui.BeginCombo("##" + id, preview, ImGuiComboFlags.HeightLarge);
        }
        finally
        {
            PopFieldStyle();
        }

        if (!isOpen)
            return;

        try
        {
            drawOptions();
        }
        finally
        {
            ImGui.EndCombo();
        }
    }

    /// <summary>Écrit un texte coloré avec retour à la ligne.</summary>
    /// <param name="text">Texte affiché.</param>
    /// <param name="color">Couleur du texte.</param>
    /// <param name="width">Largeur avant retour à la ligne.</param>
    public void WrappedText(string text, Vector4 color, float width)
    {
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
        try
        {
            ColoredText(text, color);
        }
        finally
        {
            ImGui.PopTextWrapPos();
        }
    }

    /// <summary>Écrit un texte dans la grande police, centré en hauteur, ou en taille normale s'il ne tient pas.</summary>
    /// <param name="text">Texte affiché.</param>
    /// <param name="color">Couleur du texte.</param>
    /// <param name="maxWidth">Largeur disponible.</param>
    /// <param name="height">Hauteur dans laquelle centrer le texte.</param>
    public void LargeText(string text, Vector4 color, float maxWidth, float height)
    {
        using (_diceFont.Push())
        {
            if (ImGui.CalcTextSize(text).X <= maxWidth)
            {
                CenteredText(text, color, height);
                return;
            }
        }

        CenteredText(text, color, height);
    }

    /// <summary>Dessine des choix de même largeur et sélectionne celui qui est cliqué.</summary>
    /// <param name="id">Identifiant stable du groupe.</param>
    /// <param name="labels">Libellés des choix.</param>
    /// <param name="selected">Index sélectionné, mis à jour par référence.</param>
    /// <param name="totalWidth">Largeur du groupe, déjà mise à l'échelle, ou null pour toute la place libre.</param>
    /// <returns>Vrai si la sélection a changé.</returns>
    public bool SegmentedChoice(string id, IReadOnlyList<string> labels, ref int selected, float? totalWidth = null)
    {
        ArgumentNullException.ThrowIfNull(labels);
        if (labels.Count == 0)
            return false;
        if (selected < 0 || selected >= labels.Count)
            throw new ArgumentOutOfRangeException(nameof(selected));

        ImGui.PushID(id);
        try
        {
            var previous = selected;
            var spacing = ImGui.GetStyle().ItemSpacing.X;
            var width = WidgetLayout.SegmentedButtonWidth(
                totalWidth ?? ImGui.GetContentRegionAvail().X,
                labels.Count,
                spacing);

            for (var i = 0; i < labels.Count; i++)
            {
                if (i > 0)
                    ImGui.SameLine();
                if (Button(
                        labels[i] + "##" + i.ToString(CultureInfo.InvariantCulture),
                        i == selected ? ButtonKind.Primary : ButtonKind.Normal,
                        new Vector2(width, Scale(32f))))
                    selected = i;
            }

            return previous != selected;
        }
        finally
        {
            ImGui.PopID();
        }
    }

    /// <summary>Dessine un compteur borné avec une valeur centrée de largeur fixe.</summary>
    /// <param name="id">Identifiant stable du compteur.</param>
    /// <param name="value">Valeur actuelle, mise à jour par référence.</param>
    /// <param name="minimum">Limite minimale.</param>
    /// <param name="maximum">Limite maximale.</param>
    /// <param name="format">Écriture de la valeur, ou null pour le nombre seul.</param>
    /// <param name="valueWidth">Largeur réservée à la valeur, avant mise à l'échelle.</param>
    /// <returns>Vrai si la valeur a changé.</returns>
    public bool Counter(
        string id,
        ref int value,
        int minimum,
        int maximum,
        Func<int, string>? format = null,
        float valueWidth = 40f)
    {
        if (minimum > maximum)
            throw new ArgumentException("Le minimum ne peut pas dépasser le maximum.", nameof(maximum));

        ImGui.PushID(id);
        try
        {
            var changed = false;
            var buttonSize = new Vector2(Scale(32f));
            if (Button("-", size: buttonSize, enabled: CounterRules.CanDecrement(value, minimum)))
            {
                value = CounterRules.Clamp(value - 1, minimum, maximum);
                changed = true;
            }

            ImGui.SameLine();
            var valuePosition = ImGui.GetCursorScreenPos();
            var valueSize = new Vector2(Scale(valueWidth), Scale(32f));
            ImGui.Dummy(valueSize);
            var valueText = format?.Invoke(value) ?? value.ToString(CultureInfo.InvariantCulture);
            var valueTextSize = ImGui.CalcTextSize(valueText);
            ImGui.GetWindowDrawList().AddText(
                valuePosition + WidgetMetrics.CenteredOffset(valueSize, valueTextSize),
                ImGui.GetColorU32(UiColors.Text),
                valueText);

            ImGui.SameLine();
            if (Button("+", size: buttonSize, enabled: CounterRules.CanIncrement(value, maximum)))
            {
                value = CounterRules.Clamp(value + 1, minimum, maximum);
                changed = true;
            }

            return changed;
        }
        finally
        {
            ImGui.PopID();
        }
    }

    /// <summary>Dessine une case à cocher de 20 px avec une coche accent.</summary>
    /// <param name="id">Identifiant stable de la case.</param>
    /// <param name="label">Libellé affiché.</param>
    /// <param name="value">État coché, mis à jour par référence.</param>
    /// <param name="maxWidth">Largeur maximale, au-delà de laquelle le libellé est coupé avec une infobulle.</param>
    /// <param name="enabled">Indique si la case accepte les clics.</param>
    /// <param name="disabledReason">Raison affichée en infobulle lorsque la case est désactivée.</param>
    /// <returns>Vrai si la case a été cliquée.</returns>
    public bool Checkbox(
        string id,
        string label,
        ref bool value,
        float maxWidth = float.MaxValue,
        bool enabled = true,
        string? disabledReason = null)
    {
        var labelWidth = Math.Max(0f, maxWidth - Scale(20f) - ImGui.GetStyle().ItemSpacing.X);
        var visible = TextTruncator.Truncate(label, labelWidth, text => ImGui.CalcTextSize(text).X);
        var clicked = Choice(id, visible, value, radio: false, enabled);
        if (ImGui.IsItemHovered())
        {
            if (!enabled && !string.IsNullOrEmpty(disabledReason))
                Tooltip(disabledReason);
            else if (visible != label)
                Tooltip(label);
        }

        if (clicked)
            value = !value;
        return clicked;
    }

    /// <summary>Dessine un bouton radio de 20 px avec un point accent lorsqu'il est actif.</summary>
    /// <param name="id">Identifiant stable du radio.</param>
    /// <param name="label">Libellé affiché.</param>
    /// <param name="active">Indique si le radio est sélectionné.</param>
    /// <param name="enabled">Indique si le radio accepte les clics.</param>
    /// <param name="disabledReason">Raison affichée en infobulle lorsque le radio est désactivé.</param>
    /// <returns>Vrai si le radio a été cliqué.</returns>
    public bool Radio(string id, string label, bool active, bool enabled = true, string? disabledReason = null)
    {
        var clicked = Choice(id, label, active, radio: true, enabled);
        if (!enabled && !string.IsNullOrEmpty(disabledReason) && ImGui.IsItemHovered())
            Tooltip(disabledReason);
        return clicked;
    }

    /// <summary>Dessine un dé carré de 56 px avec son chiffre centré dans la police dédiée.</summary>
    /// <param name="text">Chiffre déjà formaté selon les règles du jet.</param>
    /// <param name="succeeded">Indique si le dé est réussi.</param>
    /// <param name="highlight">Mise en avant pendant l'attente, de 0 à 1 : le dé se soulève et s'éclaire.</param>
    public void Die(string text, bool succeeded, float highlight = 0f)
    {
        var size = new Vector2(Scale(56f));
        var position = ImGui.GetCursorScreenPos() - new Vector2(0f, Scale(4f) * highlight);
        var border = succeeded ? UiColors.Success : Vector4.Lerp(UiColors.FieldBorder, UiColors.Accent, highlight);
        var textColor = succeeded ? UiColors.White : Vector4.Lerp(UiColors.MutedText, UiColors.White, highlight);
        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(
            position,
            position + size,
            ImGui.GetColorU32(succeeded ? UiColors.DieSuccessBackground : UiColors.CardBackground),
            Rounding);
        drawList.AddRect(
            position,
            position + size,
            ImGui.GetColorU32(border),
            Rounding);
        ImGui.Dummy(size);

        using (_diceFont.Push())
        {
            var textSize = ImGui.CalcTextSize(text);
            drawList.AddText(
                position + WidgetMetrics.CenteredOffset(size, textSize),
                ImGui.GetColorU32(textColor),
                text);
        }
    }

    /// <summary>Dessine un segment de 14 × 8 par niveau, plein ou vide avec bord accent.</summary>
    /// <param name="id">Identifiant stable de la jauge.</param>
    /// <param name="level">Niveau actuel.</param>
    /// <param name="maxLevel">Nombre maximal de niveaux.</param>
    public void LevelGauge(string id, int level, int maxLevel)
    {
        ImGui.PushID(id);
        try
        {
            var segments = LevelGaugeModel.GetSegments(level, maxLevel);
            var segmentSize = Scale(new Vector2(GaugeSegmentWidth, 8f));
            var spacing = Scale(GaugeSpacing);
            // Centrée sur la ligne de texte qu'elle accompagne.
            var cellSize = new Vector2(segmentSize.X, Math.Max(segmentSize.Y, ImGui.GetTextLineHeight()));
            for (var i = 0; i < segments.Count; i++)
            {
                if (i > 0)
                    ImGui.SameLine(0f, spacing);

                var position = ImGui.GetCursorScreenPos() + WidgetMetrics.CenteredOffset(cellSize, segmentSize);
                ImGui.Dummy(cellSize);
                var drawList = ImGui.GetWindowDrawList();
                if (segments[i])
                    drawList.AddRectFilled(position, position + segmentSize, ImGui.GetColorU32(UiColors.Accent));
                drawList.AddRect(position, position + segmentSize, ImGui.GetColorU32(UiColors.Accent));

                if (ImGui.IsItemHovered())
                    Tooltip(LevelGaugeModel.GetTooltip(level, maxLevel));
            }
        }
        finally
        {
            ImGui.PopID();
        }
    }

    /// <summary>Dessine une ligne avec nom, jauge, étiquettes, description et actions à droite.</summary>
    /// <param name="id">Identifiant stable de la ligne.</param>
    /// <param name="content">Contenu de la ligne.</param>
    /// <param name="separated">Indique si un trait discret sépare la ligne de la précédente.</param>
    public void ItemRow(string id, ItemRowContent content, bool separated = false)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (separated)
            ItemSeparator();
        ImGui.PushID(id);
        try
        {
            var style = ImGui.GetStyle();
            var position = ImGui.GetCursorPos();
            var availableWidth = ImGui.GetContentRegionAvail().X;
            var actionsWidth = 0f;
            foreach (var action in content.Actions)
                actionsWidth += ButtonWidth(action.Label) + style.ItemSpacing.X;
            var textWidth = WidgetLayout.ItemTextWidth(availableWidth, actionsWidth, 0f);

            DrawItemTitle(content, textWidth);
            // Description collée à son nom : l'écart normal sépare deux éléments.
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() - style.ItemSpacing.Y + Scale(2f));
            if (content.Highlight is var (highlight, highlightColor))
            {
                WrappedText(highlight, highlightColor, textWidth);
                ImGui.SetCursorPosY(ImGui.GetCursorPosY() - style.ItemSpacing.Y + Scale(2f));
            }

            if (content.Refusal is { } refusal)
            {
                WrappedText(refusal, UiColors.MutedText, textWidth);
                if (content.Description.Length > 0 && ImGui.IsItemHovered())
                    Tooltip(content.Description);
            }
            else if (content.Description.Length > 0)
            {
                WrappedText(content.Description, UiColors.LabelText, textWidth);
            }

            if (content.Actions.Count == 0)
                return;

            var bottom = ImGui.GetCursorPosY();
            ImGui.SetCursorPos(new Vector2(position.X + availableWidth - actionsWidth + style.ItemSpacing.X, position.Y));
            DrawItemActions(content.Actions);

            // La ligne suivante commence sous le plus bas des deux : texte ou boutons.
            if (ImGui.GetCursorPosY() < bottom)
                ImGui.SetCursorPosY(bottom);
        }
        finally
        {
            ImGui.PopID();
        }
    }

    private static void ItemSeparator()
    {
        var start = ImGui.GetCursorScreenPos();
        ImGui.GetWindowDrawList().AddLine(
            start,
            start + new Vector2(ImGui.GetContentRegionAvail().X, 0f),
            ImGui.GetColorU32(UiColors.ItemSeparator));
        ImGui.Dummy(new Vector2(0f, 1f));
    }

    private void DrawItemTitle(ItemRowContent content, float textWidth)
    {
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        SingleLineText(content.Name, content.Refusal is null ? UiColors.Text : UiColors.MutedText, textWidth);
        var usedWidth = ImGui.GetItemRectSize().X;

        void PlaceNext(float width)
        {
            if (WidgetLayout.FitsOnLine(usedWidth, width, spacing, textWidth))
            {
                ImGui.SameLine();
                usedWidth += spacing + width;
            }
            else
            {
                usedWidth = width;
            }
        }

        if (content.Gauge is var (level, maxLevel))
        {
            PlaceNext(GaugeWidth(maxLevel));
            LevelGauge("gauge", level, maxLevel);
        }

        foreach (var tag in content.Tags)
        {
            var textSize = ImGui.CalcTextSize(tag.Text).X;
            PlaceNext(tag.HasStar ? StarWidth() + spacing + textSize : textSize);
            if (tag.HasStar)
            {
                Star();
                ImGui.SameLine();
            }

            ColoredText(tag.Text, tag.Color);
        }
    }

    private void DrawItemActions(IReadOnlyList<ItemRowAction> actions)
    {
        for (var i = 0; i < actions.Count; i++)
        {
            if (i > 0)
                ImGui.SameLine();

            var action = actions[i];
            ImGui.PushID(action.Id);
            try
            {
                if (Button(
                        action.Label,
                        action.Kind,
                        enabled: action.Enabled,
                        disabledReason: action.DisabledReason))
                    action.Callback();
            }
            finally
            {
                ImGui.PopID();
            }
        }
    }

    /// <summary>Dessine un portrait à ratio préservé ou une icône User centrée sur fond bouton.</summary>
    /// <param name="id">Identifiant stable du portrait.</param>
    /// <param name="portrait">Texture prête à afficher, ou null pour le placeholder.</param>
    /// <param name="boxSize">Côté de la boîte carrée avant mise à l'échelle.</param>
    public void Portrait(string id, PortraitInfo? portrait, float boxSize)
    {
        if (boxSize <= 0f)
            throw new ArgumentOutOfRangeException(nameof(boxSize));

        ImGui.PushID(id);
        try
        {
            var size = new Vector2(Scale(boxSize));
            var position = ImGui.GetCursorScreenPos();
            var drawList = ImGui.GetWindowDrawList();
            drawList.AddRectFilled(position, position + size, ImGui.GetColorU32(UiColors.Button), Rounding);

            if (portrait is null)
            {
                var icon = FontAwesomeIcon.User.ToIconString();
                using (_uiBuilder.IconFontHandle.Push())
                {
                    var iconSize = ImGui.CalcTextSize(icon);
                    drawList.AddText(
                        position + WidgetMetrics.CenteredOffset(size, iconSize),
                        ImGui.GetColorU32(UiColors.MutedText),
                        icon);
                }

                ImGui.Dummy(size);
            }
            else
            {
                var fitted = WidgetLayout.FitPortrait(
                    portrait.Width,
                    portrait.Height,
                    boxSize,
                    boxSize);
                var imageSize = Scale(fitted);
                ImGui.SetCursorScreenPos(position + WidgetMetrics.CenteredOffset(size, imageSize));
                ImGui.Image(portrait.Handle, imageSize);
                ImGui.SetCursorScreenPos(position);
                ImGui.Dummy(size);
            }
        }
        finally
        {
            ImGui.PopID();
        }
    }

    /// <summary>Dessine une icône Star en couleur attention.</summary>
    public void Star()
    {
        using (_uiBuilder.IconFontHandle.Push())
        {
            var colors = 0;
            try
            {
                ImGui.PushStyleColor(ImGuiCol.Text, UiColors.Warning); colors++;
                ImGui.TextUnformatted(FontAwesomeIcon.Star.ToIconString());
            }
            finally
            {
                if (colors > 0)
                    ImGui.PopStyleColor(colors);
            }
        }
    }

    private float StarWidth()
    {
        using (_uiBuilder.IconFontHandle.Push())
            return ImGui.CalcTextSize(FontAwesomeIcon.Star.ToIconString()).X;
    }

    private static float GaugeWidth(int maxLevel)
        => Scale(maxLevel * GaugeSegmentWidth + Math.Max(0, maxLevel - 1) * GaugeSpacing);

    /// <summary>Libère le handle de la police des dés.</summary>
    public void Dispose() => _diceFont.Dispose();

    private static Vector2 CenteredFramePadding(float height)
        => new(
            ImGui.GetStyle().FramePadding.X,
            Math.Max(0f, WidgetMetrics.CenteredOffset(
                new Vector2(0f, height),
                new Vector2(0f, ImGui.GetTextLineHeight())).Y));

    private static void PushFieldStyle()
    {
        ImGui.PushStyleColor(ImGuiCol.Border, UiColors.FieldBorder);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, CenteredFramePadding(Scale(32f)));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1f);
    }

    private static void PopFieldStyle()
    {
        ImGui.PopStyleVar(2);
        ImGui.PopStyleColor();
    }

    private void CenteredText(string text, Vector4 color, float height)
    {
        var offset = WidgetMetrics.CenteredOffset(new Vector2(0f, height), new Vector2(0f, ImGui.CalcTextSize(text).Y));
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + offset.Y);
        ColoredText(text, color);
    }

    private static bool Choice(string id, string label, bool active, bool radio, bool enabled = true)
    {
        ImGui.PushID(id);
        try
        {
            var boxSize = Scale(20f);
            var style = ImGui.GetStyle();
            var textSize = ImGui.CalcTextSize(label);
            var height = Math.Max(boxSize, textSize.Y);
            var width = WidgetLayout.ChoiceWidth(boxSize, textSize.X, style.ItemSpacing.X);
            var position = ImGui.GetCursorScreenPos();
            var clicked = ImGui.InvisibleButton("##choice", new Vector2(width, height)) && enabled;
            var hovered = enabled && ImGui.IsItemHovered();
            var boxPosition = position + WidgetMetrics.CenteredOffset(
                new Vector2(boxSize, height),
                new Vector2(boxSize, boxSize));
            var boxVector = new Vector2(boxSize);
            var drawList = ImGui.GetWindowDrawList();
            var borderColor = ImGui.GetColorU32(
                !enabled ? UiColors.FieldBorder : hovered || active ? UiColors.Accent : UiColors.LabelText);
            var backgroundColor = ImGui.GetColorU32(UiColors.FieldBackground);
            var accentColor = ImGui.GetColorU32(enabled ? UiColors.Accent : UiColors.MutedText);

            if (radio)
            {
                var center = boxPosition + WidgetMetrics.CenteredOffset(boxVector, Vector2.Zero);
                drawList.AddCircleFilled(center, boxSize / 2f, backgroundColor);
                drawList.AddCircle(center, boxSize / 2f, borderColor);
                if (active)
                    drawList.AddCircleFilled(center, boxSize / 4f, accentColor);
            }
            else
            {
                drawList.AddRectFilled(boxPosition, boxPosition + boxVector, backgroundColor, Rounding);
                drawList.AddRect(boxPosition, boxPosition + boxVector, borderColor, Rounding);
                if (active)
                {
                    var first = boxPosition + Scale(new Vector2(4f, 10f));
                    var second = boxPosition + Scale(new Vector2(9f, 15f));
                    var third = boxPosition + Scale(new Vector2(16f, 5f));
                    drawList.AddLine(first, second, accentColor, Scale(2f));
                    drawList.AddLine(second, third, accentColor, Scale(2f));
                }
            }

            var verticalOffset = WidgetMetrics.CenteredOffset(
                new Vector2(0f, height),
                new Vector2(0f, textSize.Y));
            drawList.AddText(
                position + new Vector2(boxSize + style.ItemSpacing.X, verticalOffset.Y),
                ImGui.GetColorU32(!enabled ? UiColors.MutedText : active ? UiColors.Text : UiColors.LabelText),
                label);
            return clicked;
        }
        finally
        {
            ImGui.PopID();
        }
    }

    private static float Rounding => Scale(4f);

    private static float Scale(float value) => WidgetMetrics.Scale(value, ImGuiHelpers.GlobalScale);

    private static Vector2 Scale(Vector2 value) => WidgetMetrics.Scale(value, ImGuiHelpers.GlobalScale);

    private static void Tooltip(string text)
    {
        ImGui.BeginTooltip();
        try
        {
            ImGui.PushTextWrapPos(Scale(TooltipWidth));
            ImGui.TextUnformatted(text);
            ImGui.PopTextWrapPos();
        }
        finally
        {
            ImGui.EndTooltip();
        }
    }
}
