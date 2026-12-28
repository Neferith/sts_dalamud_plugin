using FluentAssertions;
using Sts.Api.Tests.Reference;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.DataSource;
using Sts.Domain.Repository;
using STS.Export;
using Xunit;

namespace Sts.Api.Tests.Api;

/// <summary>Tests de l'export d'une fiche pour Discord.</summary>
public class ExportCharacterDiscordTests
{
    /// <summary>Tous les passifs sont écrits, même si deux certifications donnent le même, et les connaissances à part.</summary>
    [Fact]
    public void Execute_Passifs_ChoisiEtCertifies()
    {
        var source = new FileDataSource();
        var export = new ExportCharacterDiscordUseCase(
            new DefaultTraitRepository(source), new DefaultJobRepository(source), new DefaultAbilityRepository(source),
            new DefaultActionRepository(source));

        var text = export.Execute(new Character
        {
            OriginTraitId = "noble",
            Certifications =
            [
                new Certification { Name = "Enfant des bois", LinkedOriginTraitId = "forestier" },
                new Certification { Name = "Bis", LinkedOriginTraitId = "forestier" },
                new Certification { Name = "Histoire (Eorzea)", LinkedOriginTraitId = "savoir_histoire" },
            ],
        }).ReplaceLineEndings("\n");

        text.Should().Contain("""
            ## Passifs :
            - **Noble** :
            > Reroll supplémentaire en environnement aisé.
            > Déblocage : trois events en environnement Noble, et une leçon sur comment se tenir en société.
            - **Forestier** *(★ Enfant des bois — gratuit)* :
            > Reroll supplémentaire en environnement forestier.
            > Déblocage : trois events en environnement Forestier, et une leçon sur ce type d'environnement.

            ## Connaissances :
            - Histoire (Eorzea)

            ## Traits :
            - Aucun

            ## Certifications :
            - **Enfant des bois**
            > Trait d'origine gratuit : Forestier
            - **Bis**
            > Trait d'origine gratuit : Forestier

            ## Inventaire :
            """.ReplaceLineEndings("\n"));
    }

    private sealed class FileDataSource : IDataSource
    {
        public DataModel Load() => TemporaryDatabase.ReferenceData;
    }
}
