using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using SceneLog.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.Windows;

/// <summary>
/// Logique pure de la fenêtre principale (lot 8.1), testable sans ImGui ni Dalamud :
/// dernière scène à proposer, texte du bandeau, coupe de texte long.
/// </summary>
public static class MainWindowModel
{
    /// <summary>
    /// Dernière scène à proposer en bas de l'onglet Enregistrement : la plus récente
    /// TERMINÉE (EndedAt, sinon StartedAt). Null s'il n'y en a aucune.
    /// </summary>
    public static Scene? LastFinishedScene(IReadOnlyList<Scene> scenes)
        => scenes
            .Where(s => s.Status == SceneStatus.Finished)
            .OrderByDescending(s => s.EndedAt ?? s.StartedAt)
            .FirstOrDefault();

    /// <summary>
    /// Texte du bandeau de la scène en cours : « mm:ss  Titre, N ligne(s) » en
    /// enregistrement — même calcul de durée que l'indicateur DTR via
    /// <see cref="SceneLogFormat.FormatElapsed"/> —, « En pause » à la place de la
    /// durée quand la scène est en pause. Le compteur est au singulier pour 0 et 1
    /// (règle française : « zéro ligne »), au pluriel sinon.
    /// </summary>
    public static string BannerText(RecorderState state, Scene scene, TimeSpan elapsed)
    {
        var head = state == RecorderState.Paused
            ? Strings.BannerPaused
            : SceneLogFormat.FormatElapsed(elapsed);
        return $"{head}  {scene.Title}, {CountLabel(scene.EntryCount, Strings.LineSingular, Strings.LinePlural)}";
    }

    /// <summary>
    /// Compteur avec le mot accordé : « 0 ligne », « 1 ligne », « 2 lignes »,
    /// « 1 message », « 24 messages ». Singulier pour 0 et 1 (règle française),
    /// pluriel au-delà. Fonction commune à tous les compteurs de la fenêtre.
    /// </summary>
    public static string CountLabel(int count, string singular, string plural)
        => $"{count} {(count <= 1 ? singular : plural)}";

    /// <summary>
    /// Coupe un texte long avec « … » pour tenir dans une largeur donnée.
    /// <paramref name="measure"/> mesure la largeur rendue d'un texte.
    /// Ne coupe jamais une paire de substitution (emoji) en deux.
    /// </summary>
    public static string FitText(string text, float width, Func<string, float> measure)
    {
        if (measure(text) <= width)
            return text;

        const string ellipsis = "…";
        var lo = 0;
        var hi = text.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (measure(text[..mid] + ellipsis) <= width)
                lo = mid;
            else
                hi = mid - 1;
        }
        // La coupe tomberait entre les deux moitiés d'une paire de substitution.
        if (lo > 0 && char.IsHighSurrogate(text[lo - 1]))
            lo--;
        return text[..lo] + ellipsis;
    }
}
