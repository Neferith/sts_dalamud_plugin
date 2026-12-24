using SceneLog.Domain.Models;
using SceneLog.Platform;
using SceneLog.Players;

namespace SceneLog.Tests.Fakes;

/// <summary>Contexte de jeu factice : lieu, joueur local et listes configurables, sans Dalamud.</summary>
public sealed class FakeGameContext : IGameContext
{
    /// <summary>Lieu renvoyé par <see cref="GetCurrentPlace"/>.</summary>
    public string CurrentPlace { get; set; } = "Taverne du Quai";

    /// <summary>Lieu en cache.</summary>
    public string? CachedPlace { get; set; } = "Lieu en cache";

    /// <summary>Joueur local renvoyé.</summary>
    public Speaker LocalPlayer { get; set; } = new("Personnage Test", "Monde Test");

    /// <inheritdoc/>
    public event Action? PlaceChanged;

    /// <inheritdoc/>
    public string GetCurrentPlace() => CurrentPlace;

    /// <inheritdoc/>
    public Speaker GetLocalPlayerSpeaker() => LocalPlayer;

    /// <inheritdoc/>
    public IReadOnlyList<PlayerCandidate> GetNearbyPlayers() => [];

    /// <inheritdoc/>
    public IReadOnlyList<PlayerCandidate> GetPartyMembers() => [];

    /// <summary>Déclenche l'événement (simule un changement de zone).</summary>
    public void RaisePlaceChanged() => PlaceChanged?.Invoke();
}
