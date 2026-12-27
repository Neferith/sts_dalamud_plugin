using System.Text.Json;
using Sts.Domain.Content.Models;
using Sts.Domain.Content.UseCases;

namespace Sts.Api.Commands;

/// <summary>
/// Commande <c>import-reference [--check] [fichier]</c> : met les données de référence en base.
/// Elle se lance à la main, l'API ne le fait jamais d'elle-même.
/// </summary>
public static class ImportReferenceCommand
{
    /// <summary>Nom de la commande.</summary>
    public const string Name = "import-reference";

    private const string CheckOption = "--check";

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
        var others = args.Skip(1).Where(arg => arg != CheckOption).ToList();
        if (others.Count > 1 || others.Any(arg => arg.StartsWith('-')))
            return Refuse(output, $"Arguments non reconnus : {string.Join(" ", others)}. Usage : {Name} [{CheckOption}] [fichier]");

        var path = Path.GetFullPath(others.FirstOrDefault() ?? Path.Combine(AppContext.BaseDirectory, "reference.json"));
        if (!File.Exists(path)) return Refuse(output, $"Fichier introuvable : {path}");
        output.WriteLine($"Fichier : {path}");

        ReferenceImportReport report;
        try
        {
            var file = ReferenceJson.Parse(await File.ReadAllTextAsync(path));
            await using var scope = services.CreateAsyncScope();
            report = await scope.ServiceProvider.GetRequiredService<IImportReferenceDataUseCase>()
                .ExecuteAsync(file, checkOnly);
        }
        catch (JsonException exception)
        {
            return Refuse(output, $"Fichier illisible : {exception.Message}");
        }

        if (report.Problems.Count > 0) return Refuse(output, string.Join(Environment.NewLine, report.Problems));

        WriteItems(output, "Ajouts", report.Added);
        WriteItems(output, "Remplacements", report.Replaced);
        WriteItems(output, "En base mais absents du fichier, conservés", report.OnlyInDatabase);
        output.WriteLine();
        output.WriteLine(report.Added.Count + report.Replaced.Count == 0
            ? "Rien à importer, la base est à jour."
            : checkOnly ? "Essai : rien n'a été écrit." : "Import terminé.");
        return 0;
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
