using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using SceneLog.Domain.Models;
using SceneLog.Players;
using System;
using System.Collections.Generic;
using Action = System.Action;

namespace SceneLog.Platform;

/// <summary>
/// <see cref="IGameContext"/> adossé aux services Dalamud. Abonné au changement de
/// zone et à la connexion dès la construction (le cache est rempli au chargement),
/// désabonné dans <see cref="Dispose"/>. Le changement de zone met à jour le cache
/// PUIS déclenche <see cref="IGameContext.PlaceChanged"/> ; la connexion met à jour
/// le cache sans événement. Garde IDisposable : c'est le PLUGIN qui le libère,
/// jamais un view model (service partagé).
/// </summary>
public sealed class DalamudGameContext : IGameContext, IDisposable
{
    private readonly IClientState _clientState;
    private readonly IDataManager _dataManager;
    private readonly IPlayerState _playerState;
    private readonly GamePlayerReader _playerReader;
    private readonly IPluginLog _log;
    private string? _cachedPlace;

    /// <summary>Initialise le contexte et remplit le cache du lieu.</summary>
    public DalamudGameContext(
        IClientState clientState,
        IDataManager dataManager,
        IPlayerState playerState,
        GamePlayerReader playerReader,
        IPluginLog log)
    {
        _clientState = clientState;
        _dataManager = dataManager;
        _playerState = playerState;
        _playerReader = playerReader;
        _log = log;

        _clientState.TerritoryChanged += OnTerritoryChanged;
        _clientState.Login += OnLogin;

        RefreshCache();
    }

    /// <inheritdoc/>
    public event Action? PlaceChanged;

    /// <inheritdoc/>
    public string? CachedPlace => _cachedPlace;

    /// <inheritdoc/>
    public string GetCurrentPlace()
    {
        try
        {
            var territoryId = _clientState.TerritoryType;
            if (territoryId == 0)
                return string.Empty;

            var sheet = _dataManager.GetExcelSheet<TerritoryType>();
            if (sheet is null)
                return string.Empty;

            var row = sheet.GetRowOrDefault(territoryId);
            if (row is null)
                return string.Empty;

            return row.Value.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
        }
        catch (Exception ex)
        {
            _log.Warning(ex, "[SceneLog] Lieu introuvable.");
            return string.Empty;
        }
    }

    /// <inheritdoc/>
    public Speaker GetLocalPlayerSpeaker() => new(
        _playerState.CharacterName ?? string.Empty,
        _playerState.HomeWorld.ValueNullable?.Name.ExtractText());

    /// <inheritdoc/>
    public IReadOnlyList<PlayerCandidate> GetNearbyPlayers() => _playerReader.ReadNearbyPlayers();

    /// <inheritdoc/>
    public IReadOnlyList<PlayerCandidate> GetPartyMembers() => _playerReader.ReadPartyMembers();

    /// <inheritdoc/>
    public void Dispose()
    {
        _clientState.TerritoryChanged -= OnTerritoryChanged;
        _clientState.Login -= OnLogin;
    }

    private void OnTerritoryChanged(uint territoryId)
    {
        // Cache d'abord : les auditeurs lisent le NOUVEAU lieu dans PlaceChanged.
        RefreshCache();
        PlaceChanged?.Invoke();
    }

    private void OnLogin() => RefreshCache();

    private void RefreshCache()
    {
        var place = GetCurrentPlace();
        _cachedPlace = string.IsNullOrEmpty(place) ? null : place;
    }
}
