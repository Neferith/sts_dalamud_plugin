using System.Text.Json;
using System.Text.Json.Nodes;
using Sts.Domain.Content.DataSources;
using Sts.Domain.Content.Models;
using Sts.Domain.DataSource;

namespace Sts.Domain.Content.UseCases;

/// <summary>Élément cité dans un compte rendu d'import.</summary>
/// <param name="Kind">Sorte d'élément (ex : « trait »).</param>
/// <param name="Name">Nom affiché.</param>
/// <param name="Fields">Champs différents, si l'élément existe déjà.</param>
public sealed record ReferenceImportItem(string Kind, string Name, IReadOnlyList<string> Fields);

/// <summary>Compte rendu d'un import, ou d'un essai.</summary>
/// <param name="Added">Éléments absents de la base.</param>
/// <param name="Different">Éléments dont le contenu n'est pas le même. Gardés tels quels, sauf si le remplacement est demandé.</param>
/// <param name="OnlyInDatabase">Éléments absents du fichier, conservés tels quels.</param>
/// <param name="Problems">Erreurs qui empêchent l'import. Rien n'est écrit s'il y en a une.</param>
public sealed record ReferenceImportReport(
    IReadOnlyList<ReferenceImportItem> Added,
    IReadOnlyList<ReferenceImportItem> Different,
    IReadOnlyList<ReferenceImportItem> OnlyInDatabase,
    IReadOnlyList<string> Problems);

/// <summary>Importe les données de référence en base.</summary>
public interface IImportReferenceDataUseCase
{
    /// <summary>
    /// Ajoute les éléments absents de la base. Ne supprime jamais rien, et ne touche à ceux qui existent
    /// que si le remplacement est demandé : ils ont pu être modifiés dans l'admin.
    /// </summary>
    /// <param name="file">Contenu du fichier.</param>
    /// <param name="checkOnly">Vrai pour un essai, qui n'écrit rien.</param>
    /// <param name="replace">Vrai pour remplacer aussi les éléments différents.</param>
    /// <returns>Ce qui a changé, ou changerait.</returns>
    Task<ReferenceImportReport> ExecuteAsync(DataModel file, bool checkOnly, bool replace = false);
}

/// <inheritdoc cref="IImportReferenceDataUseCase"/>
public sealed class ImportReferenceDataUseCase(IReferenceDataSource source) : IImportReferenceDataUseCase
{
    /// <inheritdoc/>
    public async Task<ReferenceImportReport> ExecuteAsync(DataModel file, bool checkOnly, bool replace = false)
    {
        var import = new Import(replace);
        var database = source.Load();
        import.Compare("caractéristique", database.Characteristics, file.Characteristics, item => item.Name);
        import.Compare("type d'action", database.ActionTypes, file.ActionTypes, item => item.Name);
        import.Compare("action", database.Actions, file.Actions, item => item.Name);
        import.Compare("trait", database.Traits, file.Traits, item => item.Name);
        import.Compare("job", database.Jobs, file.Jobs, item => item.Name);
        import.Compare("compétence", database.Abilities, file.Abilities, item => item.Name);

        var problems = ReferenceDataRules.FindProblems(import.Result);
        var hasChanges = import.Added.Count > 0 || (replace && import.Different.Count > 0);
        if (problems.Count == 0 && hasChanges && !checkOnly) await source.SaveAsync(import.Changes);

        return new(import.Added, import.Different, import.OnlyInDatabase, problems);
    }

    /// <summary>Import en préparation : ce qu'il faut écrire, et la base telle qu'elle serait ensuite.</summary>
    private sealed class Import(bool replace)
    {
        internal DataModel Changes { get; } = new();
        internal DataModel Result { get; } = new();
        internal List<ReferenceImportItem> Added { get; } = [];
        internal List<ReferenceImportItem> Different { get; } = [];
        internal List<ReferenceImportItem> OnlyInDatabase { get; } = [];

        internal void Compare<T>(string kind, List<T> database, List<T> file, Func<T, string> nameOf)
            where T : class, IHasId
        {
            var fileIds = file.Select(item => item.Id).ToHashSet();
            var kept = database.Where(item => !fileIds.Contains(item.Id)).ToList();
            OnlyInDatabase.AddRange(kept.Select(item => new ReferenceImportItem(kind, nameOf(item), [])));
            Result.ListOf<T>().AddRange(kept);

            foreach (var item in file)
            {
                var current = database.FirstOrDefault(known => known.Id == item.Id);
                var fields = current is null ? [] : ChangedFields(current, item);
                var isWritten = current is null || (replace && fields.Count > 0);
                Result.ListOf<T>().Add(isWritten ? item : current!);
                if (isWritten) Changes.ListOf<T>().Add(item);

                if (current is null) Added.Add(new(kind, nameOf(item), fields));
                else if (fields.Count > 0) Different.Add(new(kind, nameOf(item), fields));
            }
        }

        private static List<string> ChangedFields<T>(T before, T after)
        {
            var old = JsonSerializer.SerializeToNode(before)!.AsObject();
            return JsonSerializer.SerializeToNode(after)!.AsObject()
                .Where(field => !JsonNode.DeepEquals(field.Value, old[field.Key]))
                .Select(field => field.Key)
                .ToList();
        }
    }
}
