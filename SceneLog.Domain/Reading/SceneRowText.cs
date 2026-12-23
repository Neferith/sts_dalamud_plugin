using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Reading;

/// <summary>
/// Texte d'une ligne de la fenêtre de lecture (lot 8.3), AVANT la colonne d'heure
/// et la raison — composés par la fenêtre. Le nom en tête de texte est exposé à part
/// pour être redessiné en couleur par-dessus (AddText).
/// </summary>
/// <param name="Text">Texte complet de la ligne, sans l'heure ni la raison.</param>
/// <param name="NamePrefix">Nom en tête de <see cref="Text"/> à redessiner en couleur, null s'il n'y en a pas (ou s'il n'est pas en tête).</param>
/// <param name="Reason">Raison du masquage pour une ligne masquée, null sinon.</param>
public sealed record RowDisplayText(string Text, string? NamePrefix, HiddenReason? Reason);

/// <summary>
/// Composition du texte des lignes de la fenêtre de lecture (lot 8.3) : applique la
/// règle PARTAGÉE avec l'export (<see cref="LineTextPreparer"/>) — parole
/// « Nom : texte », emote « Nom texte », émote standard et /random (texte seul,
/// « Nom — » plié si le nom est absent), jet STS « Nom — texte », locuteur null :
/// texte seul — avec remplacement des alias dans le nom ET dans le texte. Logique
/// pure, testable sans ImGui.
/// </summary>
public static class SceneRowText
{
    /// <summary>Compose le texte d'affichage d'une ligne (hors séparateur de lieu, géré par la fenêtre).</summary>
    public static RowDisplayText Format(Scene scene, SceneDisplayRow row, AliasReplacer replacer)
    {
        var isRoll = RollDetector.IsRoll(row.Channel, row.Text);
        var resolved = LineTextPreparer.Resolve(
            scene, row.Channel, row.Speaker, row.Text, isRoll, replacer, includeWorld: false);

        var text = resolved.Kind switch
        {
            PreparedLineKind.Speech => $"{resolved.DisplayName} : {resolved.Text}",
            PreparedLineKind.Emote => $"{resolved.DisplayName}{EmoteText(resolved.Text)}",
            PreparedLineKind.Roll => $"{resolved.DisplayName} — {resolved.Text}",
            _ => resolved.Text, // StandardEmote, Random, Plain : texte seul (préfixe déjà plié)
        };

        // Le nom n'est redessiné en couleur que s'il est réellement en tête de texte.
        var namePrefix = resolved.DisplayName;
        if (namePrefix is not null && !text.StartsWith(namePrefix, StringComparison.Ordinal))
            namePrefix = null;

        return new RowDisplayText(text, namePrefix, row.IsHidden ? row.Reason : null);
    }

    /// <summary>
    /// Texte d'emote : une espace sépare le nom du texte si le texte n'en commence pas
    /// par une (TextSanitizer retire l'espace de tête à la capture). Même règle que
    /// EmoteText dans MarkdownRender / HtmlExporter.
    /// </summary>
    private static string EmoteText(string text)
        => text.StartsWith(' ') ? text : " " + text;
}
