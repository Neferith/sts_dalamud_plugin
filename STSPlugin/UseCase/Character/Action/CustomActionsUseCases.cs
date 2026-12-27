using System;
using System.Linq;
using System.Threading.Tasks;
using Sts.Domain;
using Sts.Domain.Character;

namespace STSPlugin.CharacterUseCases;

/// <summary>Cas d'usage : créer une action personnalisée pour un personnage.</summary>
public interface CreateCustomActionUseCase
{
    /// <summary>
    /// Crée une action personnalisée et la persiste dans la fiche du personnage.
    /// Si une sélection existe, l'action y est ajoutée dans le même enregistrement.
    /// </summary>
    /// <param name="character">Le personnage cible.</param>
    /// <param name="name">Nom de l'action.</param>
    /// <param name="details">Jet décrit. Une valeur absente est demandée au moment de lancer.</param>
    /// <returns>L'action créée.</returns>
    Task<RollAction> ExecuteAsync(Character character, string name, ActionDetails details);
}

/// <summary>Implémentation par défaut de <see cref="CreateCustomActionUseCase"/>.</summary>
public class DefaultCreateCustomActionUseCase : CreateCustomActionUseCase
{
    private readonly ICharacterRepository _characterRepository;

    public DefaultCreateCustomActionUseCase(ICharacterRepository characterRepository)
        => _characterRepository = characterRepository;

    /// <inheritdoc/>
    public async Task<RollAction> ExecuteAsync(Character character, string name, ActionDetails details)
    {
        var action = new RollAction
        {
            Id           = Guid.NewGuid().ToString(),
            Name         = name.Trim(),
            // La 25.5 ne garde que les contextes : sans eux, l'action serait perdue après un enregistrement.
            Contexts     = [.. LegacyContexts.From(details)],
            Details      = details,
            IsPredefined = false,
        };

        character.CustomActions.Add(action);
        // Une sélection vide affiche déjà toutes les actions.
        if (character.QuickbarActionIds.Count > 0)
            character.QuickbarActionIds.Add(action.Id);
        await _characterRepository.SaveAsync(character);
        return action;
    }
}

/// <summary>
/// Cas d'usage : supprimer une action personnalisée d'un personnage.
/// Les actions prédéfinies ne peuvent pas être supprimées.
/// </summary>
public interface DeleteCustomActionUseCase
{
    /// <summary>
    /// Supprime l'action personnalisée du personnage et de sa sélection, puis persiste la modification.
    /// Si l'action est prédéfinie ou introuvable, l'opération est ignorée.
    /// </summary>
    /// <param name="character">Le personnage cible.</param>
    /// <param name="actionId">L'identifiant de l'action à supprimer.</param>
    Task ExecuteAsync(Character character, string actionId);
}

/// <summary>Implémentation par défaut de <see cref="DeleteCustomActionUseCase"/>.</summary>
public class DefaultDeleteCustomActionUseCase : DeleteCustomActionUseCase
{
    private readonly ICharacterRepository _characterRepository;

    public DefaultDeleteCustomActionUseCase(ICharacterRepository characterRepository)
        => _characterRepository = characterRepository;

    /// <inheritdoc/>
    public async Task ExecuteAsync(Character character, string actionId)
    {
        var action = character.CustomActions.FirstOrDefault(a => a.Id == actionId);
        if (action is null || action.IsPredefined) return;

        character.CustomActions.Remove(action);
        character.QuickbarActionIds.Remove(actionId);
        await _characterRepository.SaveAsync(character);
    }
}
