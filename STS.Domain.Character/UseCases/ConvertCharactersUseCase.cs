using System.Collections.Generic;
using System.Threading.Tasks;

namespace Sts.Domain.Character;

/// <summary>Fiche convertie, ou à convertir.</summary>
/// <param name="Name">Nom du personnage.</param>
/// <param name="Topics">Sujets ajoutés. Vide si seuls ses raccourcis changent.</param>
public sealed record ConvertedCharacter(string Name, IReadOnlyList<string> Topics);

/// <summary>Convertit toutes les fiches au format de la version 26.</summary>
public interface IConvertCharactersUseCase
{
    /// <summary>Convertit les anciens traits de connaissance en sujets certifiés.</summary>
    /// <param name="checkOnly">Vrai pour un essai, qui n'écrit rien.</param>
    /// <returns>Les fiches converties, ou qui le seraient.</returns>
    Task<IReadOnlyList<ConvertedCharacter>> ExecuteAsync(bool checkOnly);
}

/// <inheritdoc cref="IConvertCharactersUseCase"/>
public sealed class ConvertCharactersUseCase(ICharacterRepository repository) : IConvertCharactersUseCase
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<ConvertedCharacter>> ExecuteAsync(bool checkOnly)
    {
        var converted = new List<ConvertedCharacter>();
        foreach (var character in await repository.GetAllAsync())
        {
            var topics = checkOnly ? LegacyKnowledge.Preview(character) : LegacyKnowledge.Convert(character);
            if (topics is null) continue;

            if (!checkOnly) await repository.SaveAsync(character);
            converted.Add(new ConvertedCharacter(character.Name, topics));
        }

        return converted;
    }
}
