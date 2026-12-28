using System.Text.Json;
using Sts.Domain.Content.Models;
using Sts.Domain.Content.UseCases;

namespace Sts.Api.Commands;

/// <summary>
/// Commande <c>import-reference [--check] [--replace] [fichier]</c> : ajoute à la base les données de référence
/// qui y manquent. Avec <c>--replace</c>, remplace aussi celles qui diffèrent, y compris si l'admin les a modifiées.
/// Elle se lance à la main, l'API ne le fait jamais d'elle-même.
/// </summary>
public static class ImportReferenceCommand
{
    /// <summary>Nom de la commande.</summary>
    public const string Name = "import-reference";

    private const string CheckOption = "--check";
    private const string ReplaceOption = "--replace";

    /// <summary>Indique si le programme est lancé pour cette commande.</summary>
    /// <param name="args">Arguments du programme.</param>
    /// <returns>Vrai si la commande est le premier argument.</returns>
    public static bool IsRequested(string[] args) => args.FirstOrDefault() == Name;

    /// <summary>Exécute la commande.</summary>
    /// <param name="services">Services de l'API.</param>
    /// <param name="args">Arguments du programme, nom de la commande compris.</param>
    /// <param name="output">Reçoit le compte rendu.</param>
    /// <returns>0 si tout va bien, 1 si l'import est refusé.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output)
    {
        var checkOnly = args.Contains(CheckOption);
        var replace = args.Contains(ReplaceOption);
        var others = args.Skip(1).Where(arg => arg is not (CheckOption or ReplaceOption)).ToList();
        if (others.Count > 1 || others.Any(arg => arg.StartsWith('-')))
            return Refuse(output, $"Arguments non reconnus : {string.Join(" ", others)}. Usage : {Name} [{CheckOption}] [{ReplaceOption}] [fichier]");

        var path = Path.GetFullPath(others.FirstOrDefault() ?? Path.Combine(AppContext.BaseDirectory, "reference.json"));
        if (!File.Exists(path)) return Refuse(output, $"Fichier introuvable : {path}");
        output.WriteLine($"Fichier : {path}");

        ReferenceImportReport report;
        try
        {
            var file = ReferenceJson.Parse(await File.ReadAllTextAsync(path));
            await using var scope = services.CreateAsyncScope();
            report = await scope.ServiceProvider.GetRequiredService<IImportReferenceDataUseCase>()
                .ExecuteAsync(file, checkOnly, replace);
        }
        catch (JsonException exception)
        {
            return Refuse(output, $"Fichier illisible : {exception.Message}");
        }

        if (report.Problems.Count > 0) return Refuse(output, string.Join(Environment.NewLine, report.Problems));

        WriteItems(output, "Ajouts", report.Added);
        WriteItems(
            output,
            replace ? "Remplacements" : $"Différents du fichier, gardés tels quels ({ReplaceOption} pour les remplacer)",
            report.Different);
        WriteItems(output, "En base mais absents du fichier, conservés", report.OnlyInDatabase);
        output.WriteLine();
        output.WriteLine(Conclude(report, checkOnly, replace));
        return 0;
    }

    private static string Conclude(ReferenceImportReport report, bool checkOnly, bool replace)
    {
        if (report.Added.Count + report.Different.Count == 0) return "Rien à importer, la base est à jour.";
        if (report.Added.Count == 0 && !replace) return "Rien à ajouter : rien n'a été écrit.";
        return checkOnly ? "Essai : rien n'a été écrit." : "Import terminé.";
    }

    private static int Refuse(TextWriter output, string reason)
    {
        output.WriteLine(reason);
        output.WriteLine("Import refusé : rien n'a été écrit.");
        return 1;
    }

    private static void WriteItems(TextWriter output, string title, IReadOnlyList<ReferenceImportItem> items)
    {
        if (items.Count == 0) return;

        output.WriteLine();
        output.WriteLine($"{title} : {items.Count}");
        foreach (var kind in items.GroupBy(item => item.Kind))
            output.WriteLine($"  {kind.Key} ({kind.Count()}) : {string.Join(", ", kind.Select(Describe))}");
    }

    private static string Describe(ReferenceImportItem item)
        => item.Fields.Count == 0 ? item.Name : $"{item.Name} [{string.Join(", ", item.Fields)}]";
}
