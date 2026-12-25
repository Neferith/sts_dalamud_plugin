using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using SceneLog.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.ViewModels;

/// <summary>
/// Logique pure de la fenêtre principale (lot 8.1), testable sans ImGui ni Dalamud :
/// dernière scène à proposer et texte du bandeau.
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
        return $"{head}  {scene.Title}, {DisplayText.CountLabel(scene.EntryCount, Strings.LineSingular, Strings.LinePlural)}";
    }
}
