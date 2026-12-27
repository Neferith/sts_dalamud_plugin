using Sts.Domain.Character;

namespace Sts.Api.Commands;

/// <summary>
/// Commande <c>convert-characters [--check]</c> : met les fiches au format de la version 26.
/// Elle se lance à la main, et peut l'être pendant que l'API tourne.
/// </summary>
public static class ConvertCharactersCommand
{
    /// <summary>Nom de la commande.</summary>
    public const string Name = "convert-characters";

    private const string CheckOption = "--check";

    /// <summary>Indique si le programme est lancé pour cette commande.</summary>
    /// <param name="args">Arguments du programme.</param>
    /// <returns>Vrai si la commande est le premier argument.</returns>
    public static bool IsRequested(string[] args) => args.FirstOrDefault() == Name;

    /// <summary>Exécute la commande. Garde une copie des fiches avant d'écrire.</summary>
    /// <param name="services">Services de l'API.</param>
    /// <param name="args">Arguments du programme, nom de la commande compris.</param>
    /// <param name="charactersPath">Fichier des fiches.</param>
    /// <param name="output">Reçoit le compte rendu.</param>
    /// <returns>0 si tout va bien, 1 si la commande est refusée.</returns>
    public static async Task<int> RunAsync(
        IServiceProvider services, string[] args, string charactersPath, TextWriter output)
    {
        var others = args.Skip(1).Where(arg => arg != CheckOption).ToList();
        if (others.Count > 0)
        {
            output.WriteLine($"Arguments non reconnus : {string.Join(" ", others)}. Usage : {Name} [{CheckOption}]");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var convert = scope.ServiceProvider.GetRequiredService<IConvertCharactersUseCase>();
        var characters = await convert.ExecuteAsync(checkOnly: true);
        if (characters.Count == 0)
        {
            output.WriteLine("Rien à convertir.");
            return 0;
        }

        output.WriteLine($"Fiches à convertir : {characters.Count}");
        foreach (var character in characters)
            output.WriteLine($"  {character.Name} : {Describe(character)}");
        output.WriteLine();
        if (args.Contains(CheckOption))
        {
            output.WriteLine("Essai : rien n'a été écrit.");
            return 0;
        }

        output.WriteLine($"Copie des fiches : {BackUp(charactersPath)}");
        var converted = await convert.ExecuteAsync(checkOnly: false);
        output.WriteLine($"Conversion terminée : {converted.Count}.");
        return 0;
    }

    private static string Describe(ConvertedCharacter character)
        => character.Topics.Count == 0 ? "raccourcis seulement" : string.Join(", ", character.Topics);

    private static string BackUp(string path)
    {
        var copy = Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(path))!,
            $"{Path.GetFileNameWithoutExtension(path)}-avant-conversion-{DateTime.Now:yyyyMMdd-HHmmss}{Path.GetExtension(path)}");
        File.Copy(path, copy);
        return copy;
    }
}
