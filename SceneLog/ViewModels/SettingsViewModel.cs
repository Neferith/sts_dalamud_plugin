using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;
using SceneLog.Platform;
using System;

namespace SceneLog.ViewModels;

/// <summary>
/// Réglages partagés de la fenêtre principale. Les listes de canaux sont toujours
/// remplacées plutôt que modifiées en place, car la capture les lit aussi.
/// </summary>
public sealed class SettingsViewModel
{
    private readonly ISettingsStore _settingsStore;
    private readonly ISetBufferMinutesUseCase _setBufferMinutes;

    /// <summary>Initialise le view model avec le stockage et l'application du tampon.</summary>
    public SettingsViewModel(
        ISettingsStore settingsStore,
        ISetBufferMinutesUseCase setBufferMinutes)
    {
        _settingsStore = settingsStore;
        _setBufferMinutes = setBufferMinutes;
    }

    /// <summary>Indique si un canal est capturé.</summary>
    public bool IsChannelEnabled(SceneChannel channel)
        => _settingsStore.Settings.GetEnabledChannels().Contains(channel);

    /// <summary>
    /// Active ou désactive un canal en remplaçant la liste, puis sauvegarde une fois.
    /// Une valeur inchangée ne fait rien.
    /// </summary>
    public void SetChannelEnabled(SceneChannel channel, bool enabled)
    {
        var settings = _settingsStore.Settings;
        if (settings.GetEnabledChannels().Contains(channel) == enabled)
            return;

        settings.EnabledChannels = settings.WithChannel(channel, enabled);
        _settingsStore.Save();
    }

    /// <summary>Durée courante du tampon, bornée à la lecture.</summary>
    public int BufferMinutes => _settingsStore.Settings.GetClampedBufferMinutes();

    /// <summary>
    /// Borne la durée de 0 à 60, l'applique à l'enregistreur PUIS la sauvegarde.
    /// Si l'application échoue, les réglages ne changent pas et rien n'est sauvegardé.
    /// </summary>
    public void SetBufferMinutes(int minutes)
    {
        var clamped = Math.Clamp(minutes, 0, 60);
        _setBufferMinutes.Execute(clamped);
        _settingsStore.Settings.BufferMinutes = clamped;
        _settingsStore.Save();
    }

    /// <summary>Conserver les jets dans les nouvelles scènes.</summary>
    public bool KeepRolls
    {
        get => _settingsStore.Settings.Cleaning.KeepRolls;
        set
        {
            var cleaning = _settingsStore.Settings.Cleaning;
            if (cleaning.KeepRolls == value)
                return;
            cleaning.KeepRolls = value;
            _settingsStore.Save();
        }
    }

    /// <summary>Retirer les parenthèses simples dans les nouvelles scènes.</summary>
    public bool CleanSimpleParentheses
    {
        get => _settingsStore.Settings.Cleaning.CleanSimpleParentheses;
        set
        {
            var cleaning = _settingsStore.Settings.Cleaning;
            if (cleaning.CleanSimpleParentheses == value)
                return;
            cleaning.CleanSimpleParentheses = value;
            _settingsStore.Save();
        }
    }
}
