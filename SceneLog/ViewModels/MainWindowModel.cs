using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using SceneLog.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.ViewModels;

/// <summary>Logique pure de la fenêtre principale : dernière scène et texte du bandeau.</summary>
public static class MainWindowModel
{
    /// <summary>Scène terminée la plus récente selon EndedAt, sinon StartedAt, ou null.</summary>
    public static Scene? LastFinishedScene(IReadOnlyList<Scene> scenes)
        => scenes
            .Where(s => s.Status == SceneStatus.Finished)
            .OrderByDescending(s => s.EndedAt ?? s.StartedAt)
            .FirstOrDefault();

    /// <summary>Texte du bandeau avec la durée partagée avec le DTR, ou « En pause ». Le compteur est au singulier pour 0 et 1.</summary>
    public static string BannerText(RecorderState state, Scene scene, TimeSpan elapsed)
    {
        var head = state == RecorderState.Paused
            ? Strings.BannerPaused
            : SceneLogFormat.FormatElapsed(elapsed);
        return $"{head}  {scene.Title}, {DisplayText.CountLabel(scene.EntryCount, Strings.LineSingular, Strings.LinePlural)}";
    }
}
