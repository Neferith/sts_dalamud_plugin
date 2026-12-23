using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using System;

namespace SceneLog.Services;

/// <summary>Formatage pur du texte de l'indicateur DTR et des durées. Testable sans Dalamud.</summary>
public static class SceneLogFormat
{
    /// <summary>
    /// Durée écoulée depuis le début de la scène — calcul PARTAGÉ entre l'indicateur
    /// DTR et le bandeau de la fenêtre principale (lot 8.1), sans le recopier.
    /// </summary>
    public static TimeSpan Elapsed(Scene scene, TimeProvider timeProvider)
        => timeProvider.GetUtcNow() - scene.StartedAt;
    /// <summary>Formate une durée en « mm:ss », ou « h:mm:ss » au-delà d'une heure.</summary>
    public static string FormatElapsed(TimeSpan elapsed)
    {
        var totalSeconds = Math.Max(0, (int)elapsed.TotalSeconds);
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds % 3600 / 60;
        var seconds = totalSeconds % 60;
        return hours > 0
            ? $"{hours}:{minutes:D2}:{seconds:D2}"
            : $"{minutes:D2}:{seconds:D2}";
    }

    /// <summary>Texte de l'indicateur : « REC mm:ss » en enregistrement, « PAUSE » en pause, vide si idle.</summary>
    public static string FormatDtrText(RecorderState state, TimeSpan elapsed) => state switch
    {
        RecorderState.Recording => Strings.DtrRecordingPrefix + FormatElapsed(elapsed),
        RecorderState.Paused => Strings.DtrPaused,
        _ => string.Empty,
    };
}
