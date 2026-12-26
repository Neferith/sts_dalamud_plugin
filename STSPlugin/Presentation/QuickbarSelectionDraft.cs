using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain.Character;

namespace STSPlugin.Presentation;

/// <summary>
/// Garde les cases changées en attendant leur enregistrement : l'affichage répond tout de suite,
/// et les clics rapprochés partent ensemble. À utiliser sur le fil principal.
/// </summary>
public sealed class QuickbarSelectionDraft
{
    private readonly CharacterEditor _editor;
    private readonly Func<IUpdateCharacterUseCase> _update;
    private Guid? _characterId;
    private List<string> _pending = [];
    private List<string>? _sent;

    /// <summary>Crée le brouillon.</summary>
    /// <param name="editor">Éditeur qui enregistre les fiches.</param>
    /// <param name="update">Use case d'enregistrement, relu à chaque envoi.</param>
    public QuickbarSelectionDraft(CharacterEditor editor, Func<IUpdateCharacterUseCase> update)
    {
        _editor = editor;
        _update = update;
    }

    /// <summary>Indique que des changements ne sont pas encore enregistrés.</summary>
    public bool HasPending => _characterId is not null;

    /// <summary>Indique si les cases d'une fiche peuvent changer.</summary>
    /// <param name="character">Fiche affichée.</param>
    /// <returns>Faux si une autre modification est en cours.</returns>
    public bool CanEdit(Character character)
        => _characterId is null ? !_editor.IsBusy : _characterId == character.Id;

    /// <summary>Donne la sélection à afficher.</summary>
    /// <param name="character">Fiche affichée.</param>
    /// <returns>La sélection en attente, ou celle de la fiche.</returns>
    public IReadOnlyList<string> Get(Character character)
        => _characterId == character.Id ? _pending : character.QuickbarActionIds;

    /// <summary>Coche ou décoche une action, sans attendre l'enregistrement.</summary>
    /// <param name="character">Fiche affichée.</param>
    /// <param name="allIds">Identifiants des actions existantes.</param>
    /// <param name="id">Action à changer.</param>
    public void Toggle(Character character, IReadOnlyList<string> allIds, string id)
    {
        if (!CanEdit(character))
            return;

        _pending = QuickbarSelection.Toggle(Get(character), allIds, id);
        _characterId = character.Id;
    }

    /// <summary>Envoie les changements dès que l'éditeur est libre. À appeler à chaque image.</summary>
    public void Update()
    {
        if (_characterId is not { } id || _editor.IsBusy)
            return;

        // Le dernier envoi est terminé : refusé, ou identique à ce qui est affiché.
        if (_sent is not null && (_editor.ErrorCharacterId == id || _sent.SequenceEqual(_pending)))
        {
            Clear();
            return;
        }

        var sent = _pending;
        var update = _update();
        _sent = sent;
        var accepted = _editor.TryRun(id, async copy =>
        {
            copy.QuickbarActionIds = [.. sent];
            await update.ExecuteAsync(copy);
            return null;
        });
        if (!accepted)
            Clear();
    }

    private void Clear()
    {
        _characterId = null;
        _pending = [];
        _sent = null;
    }
}
