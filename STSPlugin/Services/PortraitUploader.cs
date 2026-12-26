using System.IO;
using System.Threading.Tasks;
using Sts.Domain.Character;

namespace STSPlugin.Services;

/// <summary>Contrôle puis envoie un portrait choisi sur le disque.</summary>
public static class PortraitUploader
{
    /// <summary>Envoie le portrait et note son adresse dans la fiche.</summary>
    /// <param name="path">Fichier choisi.</param>
    /// <param name="character">Copie de la fiche à modifier.</param>
    /// <param name="upload">Use case d'envoi.</param>
    /// <returns>Null en cas de succès, ou le motif du refus.</returns>
    public static async Task<string?> UploadAsync(
        string path, Character character, IUploadCharacterImageUseCase upload)
    {
        var file = new FileInfo(path);
        if (!file.Exists)
            return "Fichier introuvable.";
        if (!CharacterImageRules.IsSizeAllowed(file.Length))
            return "Le fichier ne doit pas dépasser 5 Mo.";

        await using var stream = file.OpenRead();
        var (imageUrl, error) = await upload.ExecuteAsync(character.Id, stream, file.Name);
        if (error is not null)
            return error;

        character.ImageUrl = imageUrl;
        return null;
    }
}
