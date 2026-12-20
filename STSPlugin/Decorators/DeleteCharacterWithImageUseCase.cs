using Sts.Domain.Character;
using Sts.Domain.Character.DataSources;
using System;
using System.Threading.Tasks;

namespace STSPlugin.Decorators;

/// <summary>
/// Décorateur de <see cref="IDeleteCharacterUseCase"/> qui supprime aussi le portrait
/// après la suppression de la fiche.
/// En local : supprime le fichier. En remote : ne fait rien (l'API supprime avec la fiche).
/// Une erreur du stockage est loggée sans faire échouer la suppression de la fiche.
/// </summary>
public sealed class DeleteCharacterWithImageUseCase : IDeleteCharacterUseCase
{
    private readonly IDeleteCharacterUseCase _inner;
    private readonly ICharacterImageStorage _imageStorage;
    private readonly Action<Guid, Exception>? _onError;

    public DeleteCharacterWithImageUseCase(
        IDeleteCharacterUseCase inner,
        ICharacterImageStorage imageStorage,
        Action<Guid, Exception>? onError = null)
    {
        _inner = inner;
        _imageStorage = imageStorage;
        _onError = onError;
    }

    /// <inheritdoc/>
    public async Task ExecuteAsync(Guid id)
    {
        await _inner.ExecuteAsync(id);

        try
        {
            await _imageStorage.DeleteAsync(id);
        }
        catch (Exception ex)
        {
            // La fiche est déjà supprimée — logger sans faire échouer
            _onError?.Invoke(id, ex);
        }
    }
}
