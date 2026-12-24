using Dalamud.Game.Gui.Dtr;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using SceneLog.Domain.Capture;
using System;

namespace SceneLog.Services;

/// <summary>
/// Indicateur de la barre d'infos (DTR) : point d'entrée de la fenêtre principale
/// au clic, texte mis à jour avec la durée écoulée depuis StartedAt. Texte modifié
/// UNIQUEMENT s'il change, recalcul limité à 2 fois par seconde hors changement
/// d'état. S'abonne à Framework.Update à la construction et libère tout dans
/// <see cref="Dispose"/> (désabonnement et retrait de l'entrée).
/// </summary>
public sealed class DtrIndicator : IDisposable
{
    private const string DtrTitle = "SceneLog";

    private readonly IFramework _framework;
    private readonly SceneRecorder _recorder;
    private readonly TimeProvider _timeProvider;
    private readonly IDtrBarEntry _entry;
    private string _lastText = string.Empty;
    private RecorderState _lastState = RecorderState.Idle;
    private int _lastUpdateMs;

    /// <summary>Initialise l'indicateur et son entrée dans la barre d'infos.</summary>
    public DtrIndicator(
        IDtrBar dtrBar,
        IFramework framework,
        SceneRecorder recorder,
        IWindowNavigator navigator,
        TimeProvider timeProvider)
    {
        _framework = framework;
        _recorder = recorder;
        _timeProvider = timeProvider;

        _entry = dtrBar.Get(DtrTitle, new SeStringBuilder().AddText(string.Empty).Build());
        _entry.OnClick = _ => navigator.ToggleMainWindow();
        _entry.Shown = false;

        _framework.Update += OnUpdate;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _framework.Update -= OnUpdate;
        _entry.Remove();
    }

    private void OnUpdate(IFramework framework)
    {
        var state = _recorder.State;
        var nowMs = Environment.TickCount;
        var stateChanged = state != _lastState;

        // Recalcul limité à 2 Hz, sauf changement d'état (immédiat).
        if (!stateChanged && nowMs - _lastUpdateMs < 500)
            return;

        _lastState = state;
        _lastUpdateMs = nowMs;

        var shown = state != RecorderState.Idle;
        var text = string.Empty;
        if (state != RecorderState.Idle)
        {
            var scene = _recorder.CurrentScene;
            var elapsed = scene is null ? TimeSpan.Zero : SceneLogFormat.Elapsed(scene, _timeProvider);
            text = SceneLogFormat.FormatDtrText(state, elapsed);
        }

        // Ne modifier Text que si le texte change.
        if (text != _lastText)
        {
            _lastText = text;
            _entry.Text = new SeStringBuilder().AddText(text).Build();
        }

        if (_entry.Shown != shown)
            _entry.Shown = shown;
    }
}
