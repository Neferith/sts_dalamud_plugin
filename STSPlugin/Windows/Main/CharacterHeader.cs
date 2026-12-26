using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using STSPlugin.Windows.Ui;

namespace STSPlugin.Windows.Main;

/// <summary>Ligne d'un personnage : portrait, nom, rang et job, et un élément à droite.</summary>
internal static class CharacterHeader
{
    /// <summary>Hauteur de la ligne, avant mise à l'échelle.</summary>
    internal const float Height = 48f;

    /// <summary>Dessine la ligne.</summary>
    /// <param name="plugin">Plugin qui porte les portraits et les jobs.</param>
    /// <param name="character">Personnage affiché.</param>
    /// <param name="rightWidth">Largeur de l'élément de droite.</param>
    /// <param name="drawRight">Dessin de l'élément de droite, haut de 32.</param>
    internal static void Draw(Plugin plugin, Character character, float rightWidth, Action drawRight)
    {
        var widgets = plugin.Widgets;
        var spacing = ImGui.GetStyle().ItemSpacing;
        var start = ImGui.GetCursorPos();
        var height = UiTheme.Scale(Height);
        var rightX = start.X + ImGui.GetContentRegionAvail().X - rightWidth;

        widgets.Portrait("portrait", plugin.CharacterImages.GetPortrait(character), Height);
        ImGui.SameLine(0f, UiTheme.Scale(12f));

        var textX = ImGui.GetCursorPosX();
        var textWidth = rightX - spacing.X - textX;
        var lineHeight = ImGui.GetTextLineHeight();
        var gap = UiTheme.Scale(2f);
        var textY = start.Y + (height - 2f * lineHeight - gap) / 2f;
        var jobName = character.JobId is { } jobId ? plugin.JobRepository.GetById(jobId)?.Name : null;

        ImGui.SetCursorPos(new Vector2(textX, textY));
        widgets.SingleLineText(character.Name, UiColors.Text, textWidth);
        ImGui.SetCursorPos(new Vector2(textX, textY + lineHeight + gap));
        widgets.SingleLineText(
            CharacterSummary.RankAndJob(Rank.Get(character.RankKey).Label, jobName),
            UiColors.LabelText,
            textWidth);

        ImGui.SetCursorPos(new Vector2(rightX, start.Y + (height - UiTheme.Scale(32f)) / 2f));
        drawRight();

        ImGui.SetCursorPos(new Vector2(start.X, start.Y + height + spacing.Y));
    }
}
