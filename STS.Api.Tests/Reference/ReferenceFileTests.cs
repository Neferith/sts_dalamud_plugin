using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Content.Models;
using Sts.Domain.Content.UseCases;
using Xunit;

namespace Sts.Api.Tests.Reference;

/// <summary>Tests du fichier <c>reference.json</c> livré.</summary>
public class ReferenceFileTests
{
    /// <summary>Le fichier peut être importé tel quel.</summary>
    [Fact]
    public void Fichier_CompletEtSansProbleme()
    {
        var data = TemporaryDatabase.ReferenceData;

        data.IsComplete().Should().BeTrue();
        ReferenceDataRules.FindProblems(data).Should().BeEmpty();
    }

    /// <summary>
    /// Les actions personnalisées de la 25.5 sont traduites vers des types et des valeurs qui existent.
    /// En renommer un identifiant dans le fichier casserait ces actions.
    /// </summary>
    [Fact]
    public void AnciensContextes_TraduitsVersDesTypesDeclares()
    {
        var data = TemporaryDatabase.ReferenceData;
        var catalog = ActionCatalog.From(data);

        var problems = LegacyContexts.Names
            .SelectMany(context => LegacyContexts.Translate([context]))
            .Select(roll => catalog.FindProblem(roll.TypeId, roll.Values))
            .Where(problem => problem is not null);

        LegacyContexts.Names.Should().NotBeEmpty();
        problems.Should().BeEmpty();
    }
}
