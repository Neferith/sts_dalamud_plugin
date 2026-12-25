using SceneLog.Domain.Models;
using SceneLog.Platform;
using SceneLog.Players;

namespace SceneLog.Tests.Fakes;

/// <summary>Contexte de jeu factice : lieux, joueurs et compteurs de lectures.</summary>
public sealed class FakeGameContext : IGameContext
{
    private Action? _placeChanged;

    /// <summary>Lieu renvoyé par <see cref="GetCurrentPlace"/>.</summary>
    public string CurrentPlace { get; set; } = "Taverne du Quai";

    /// <summary>Lieu en cache.</summary>
    public string? CachedPlace { get; set; } = "Lieu en cache";

    /// <summary>Joueur local renvoyé.</summary>
    public Speaker LocalPlayer { get; set; } = new("Personnage Test", "Monde Test");

    /// <summary>Joueurs autour renvoyés au clic.</summary>
    public IReadOnlyList<PlayerCandidate> NearbyPlayers { get; set; } = [];

    /// <summary>Membres de l'équipe renvoyés au clic.</summary>
    public IReadOnlyList<PlayerCandidate> PartyMembers { get; set; } = [];

    /// <summary>Nombre de lectures du lieu courant.</summary>
    public int CurrentPlaceReadCount { get; private set; }

    /// <summary>Nombre de lectures du joueur local.</summary>
    public int LocalPlayerReadCount { get; private set; }

    /// <summary>Nombre de lectures des joueurs autour.</summary>
    public int NearbyReadCount { get; private set; }

    /// <summary>Nombre de lectures de l'équipe.</summary>
    public int PartyReadCount { get; private set; }

    /// <summary>Nombre d'abonnements actuellement actifs à PlaceChanged.</summary>
    public int PlaceChangedSubscriberCount { get; private set; }

    /// <inheritdoc/>
    public event Action? PlaceChanged
    {
        add
        {
            _placeChanged += value;
            PlaceChangedSubscriberCount++;
        }
        remove
        {
            _placeChanged -= value;
            PlaceChangedSubscriberCount--;
        }
    }

    /// <inheritdoc/>
    public string GetCurrentPlace()
    {
        CurrentPlaceReadCount++;
        return CurrentPlace;
    }

    /// <inheritdoc/>
    public Speaker GetLocalPlayerSpeaker()
    {
        LocalPlayerReadCount++;
        return LocalPlayer;
    }

    /// <inheritdoc/>
    public IReadOnlyList<PlayerCandidate> GetNearbyPlayers()
    {
        NearbyReadCount++;
        return NearbyPlayers;
    }

    /// <inheritdoc/>
    public IReadOnlyList<PlayerCandidate> GetPartyMembers()
    {
        PartyReadCount++;
        return PartyMembers;
    }

    /// <summary>Déclenche l'événement (simule un changement de zone).</summary>
    public void RaisePlaceChanged() => _placeChanged?.Invoke();
}
