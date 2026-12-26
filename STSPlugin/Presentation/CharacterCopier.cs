using Sts.Domain.Character;
using System;
using System.Text.Json;

namespace STSPlugin.Presentation;

/// <summary>Crée des copies profondes de fiches personnage.</summary>
public static class CharacterCopier
{
    /// <summary>Copie une fiche par aller-retour JSON.</summary>
    /// <param name="source">Fiche à copier.</param>
    /// <returns>Une copie profonde de la fiche.</returns>
    public static Character Copy(Character source)
    {
        var json = JsonSerializer.Serialize(source);
        return JsonSerializer.Deserialize<Character>(json)
            ?? throw new InvalidOperationException("La copie du personnage a échoué.");
    }
}
