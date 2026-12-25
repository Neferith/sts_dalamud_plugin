using SceneLog.Domain.Capture;
using SceneLog.Domain.Models;
using SceneLog.Domain.UseCases;
using SceneLog.Platform;
using SceneLog.Players;
using SceneLog.Services;
using SceneLog.Windows;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SceneLog.ViewModels;

/// <summary>Source de personnes proposées dans la colonne « Ajouter ».</summary>
public enum CandidateSource
{
    /// <summary>Personnes du tampon ou ayant parlé hors sélection.</summary>
    Spoken,

    /// <summary>Personnages autour du joueur, lus au clic.</summary>
    Nearby,

    /// <summary>Membres de l'équipe, lus au clic.</summary>
    Party,
}

/// <summary>Personne candidate et distance éventuelle pour la vue.</summary>
/// <param name="Speaker">Personne à ajouter.</param>
/// <param name="Distance">Distance pour la source Autour, null sinon.</param>
public sealed record CandidateRow(Speaker Speaker, float? Distance);

/// <summary>
/// Choix des participants avant le démarrage puis pendant la scène active.
/// Update() prend un instantané de la scène et du joueur local ; les propriétés ne
/// relisent jamais l'enregistreur. Autour et Équipe ne sont lus que par les actions
/// de clic. Instance partagée, volontairement pas IDisposable.
/// </summary>
public sealed class ParticipantsViewModel
{
    private readonly IRecordingStatus _recordingStatus;
    private readonly IUpdateSceneSelectionUseCase _updateSelection;
    private readonly IUiOperations _uiOperations;
    private readonly IGameContext _gameContext;

    private ParticipantMode _pendingMode = ParticipantMode.Everyone;
    private readonly List<Speaker> _pendingParticipants = [];
    private Scene? _scene;
    private Speaker _localPlayer = new(string.Empty, null);
    private IReadOnlyList<Speaker> _spokenCandidates = [];
    private IReadOnlyList<PlayerCandidate> _nearbyCandidates = [];
    private IReadOnlyList<PlayerCandidate> _partyCandidates = [];

    /// <summary>Initialise le view model avec ses dépendances, sans lire le jeu.</summary>
    public ParticipantsViewModel(
        IRecordingStatus recordingStatus,
        IUpdateSceneSelectionUseCase updateSelection,
        IUiOperations uiOperations,
        IGameContext gameContext)
    {
        _recordingStatus = recordingStatus;
        _updateSelection = updateSelection;
        _uiOperations = uiOperations;
        _gameContext = gameContext;
    }

    /// <summary>Mode courant : choix en attente ou métadonnées de la scène active.</summary>
    public ParticipantMode Mode => IsDuringScene
        ? _scene?.ParticipantMode ?? ParticipantMode.Everyone
        : _pendingMode;

    /// <summary>Participants courants, sans copie supplémentaire à chaque lecture.</summary>
    public IReadOnlyList<Speaker> Participants
    {
        get
        {
            if (!IsDuringScene)
                return _pendingParticipants;
            if (_scene is null)
                return Array.Empty<Speaker>();
            return _scene.SelectedParticipants;
        }
    }

    /// <summary>La scène affichée est active et sa copie correspond à ActiveSceneId.</summary>
    public bool IsDuringScene { get; private set; }

    /// <summary>Lignes de la colonne « Enregistrés », joueur local compris.</summary>
    public IReadOnlyList<EnrolledRow> EnrolledRows
        => ParticipantsModel.BuildEnrolledRows(Participants, _localPlayer);

    /// <summary>Candidats de la source courante, filtrés par choix et recherche.</summary>
    public IReadOnlyList<CandidateRow> Candidates
    {
        get
        {
            switch (Source)
            {
                case CandidateSource.Spoken:
                    return ParticipantsModel.FilterSpokenCandidates(_spokenCandidates, Participants, Query)
                        .Select(speaker => new CandidateRow(speaker, null))
                        .ToList();
                case CandidateSource.Nearby:
                    return PlayerCatalog.FilterNearby(_nearbyCandidates, _localPlayer, Participants, Query)
                        .Select(candidate => new CandidateRow(
                            new Speaker(candidate.Name, candidate.World), candidate.Distance))
                        .ToList();
                default:
                    return PlayerCatalog.FilterParty(_partyCandidates, _localPlayer, Participants, Query)
                        .Select(candidate => new CandidateRow(
                            new Speaker(candidate.Name, candidate.World), null))
                        .ToList();
            }
        }
    }

    /// <summary>Source courante de candidats.</summary>
    public CandidateSource Source { get; private set; } = CandidateSource.Spoken;

    /// <summary>Recherche dans les noms et mondes, sans casse ni accents.</summary>
    public string Query { get; set; } = string.Empty;

    /// <summary>Une opération UI est en cours.</summary>
    public bool IsBusy => _uiOperations.InProgress;

    /// <summary>
    /// Met à jour l'instantané une fois par image : CurrentScene et ActiveSceneId
    /// sont lus une fois chacun, puis le joueur local et les candidats « Ont parlé ».
    /// </summary>
    public void Update()
    {
        var scene = _recordingStatus.CurrentScene;
        var activeId = _recordingStatus.ActiveSceneId;
        IsDuringScene = activeId is not null && scene?.Id == activeId;
        _scene = IsDuringScene ? scene : null;
        _localPlayer = _gameContext.GetLocalPlayerSpeaker();
        _spokenCandidates = IsDuringScene
            ? _recordingStatus.OutOfSelectionSpeakers
            : _recordingStatus.RecentBufferSpeakers;
    }

    /// <summary>Change le mode en attente ou l'applique à la scène active.</summary>
    public void SetMode(ParticipantMode mode)
    {
        if (!IsDuringScene)
        {
            _pendingMode = mode;
            return;
        }
        ApplySelection(mode, Participants);
    }

    /// <summary>Ajoute une personne sans doublon par Speaker.Matches.</summary>
    public void Add(Speaker speaker)
    {
        if (!IsDuringScene)
        {
            if (!_pendingParticipants.Any(participant => participant.Matches(speaker)))
                _pendingParticipants.Add(speaker);
            return;
        }

        var participants = Participants.ToList();
        if (!participants.Any(participant => participant.Matches(speaker)))
            participants.Add(speaker);
        ApplySelection(ParticipantMode.Selected, participants);
    }

    /// <summary>Retire toutes les correspondances de la personne.</summary>
    public void Remove(Speaker speaker)
    {
        if (!IsDuringScene)
        {
            _pendingParticipants.RemoveAll(participant => participant.Matches(speaker));
            return;
        }

        ApplySelection(
            Mode,
            Participants.Where(participant => !participant.Matches(speaker)).ToList());
    }

    /// <summary>Change de source puis recharge les candidats, même si elle est identique.</summary>
    public void SelectSource(CandidateSource source)
    {
        Source = source;
        RefreshCandidates();
    }

    /// <summary>
    /// Recharge les candidats de la source courante. Autour et Équipe sont lus ici,
    /// au clic sur la source ou sur Actualiser, jamais dans Update().
    /// </summary>
    public void RefreshCandidates()
    {
        switch (Source)
        {
            case CandidateSource.Nearby:
                _nearbyCandidates = _gameContext.GetNearbyPlayers();
                break;
            case CandidateSource.Party:
                _partyCandidates = _gameContext.GetPartyMembers();
                break;
        }
    }

    /// <summary>
    /// Réinitialise le choix d'avant-démarrage après un succès : Everyone, liste
    /// vide, source Ont parlé et caches Autour/Équipe vidés. La recherche est conservée.
    /// </summary>
    public void ResetPending()
    {
        _pendingMode = ParticipantMode.Everyone;
        _pendingParticipants.Clear();
        Source = CandidateSource.Spoken;
        _nearbyCandidates = [];
        _partyCandidates = [];
    }

    private void ApplySelection(ParticipantMode mode, IReadOnlyList<Speaker> participants)
    {
        var selected = participants.ToList();
        var localPlayer = _localPlayer;
        _uiOperations.Run(() => _updateSelection.ExecuteAsync(mode, selected, localPlayer));
    }
}
