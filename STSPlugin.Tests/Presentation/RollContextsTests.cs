using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Sts.Domain;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests des contextes proposés pour une action personnalisée.</summary>
public sealed class RollContextsTests
{
    private static readonly RollAction[] Actions =
    [
        new() { Id = "defense", Name = "Défense", Contexts = ["defense"] },
        new() { Id = "attaque_melee", Name = "Attaque mêlée", Contexts = ["attaque", "attaque_melee"] },
        new() { Id = "attaque", Name = "Attaque", Contexts = ["attaque"] },
    ];

    private static readonly Trait[] Traits =
    [
        new("mentaliste", "Mentaliste", "", TraitCategory.Connaissance)
        {
            Effects = [new TraitEffect(TraitEffectType.BonusSuccess, 1, Context: "attaque_mentale")],
        },
        new("polyvalence", "Polyvalence", "", TraitCategory.Connaissance)
        {
            Effects = [new TraitEffect(TraitEffectType.BonusRerolls, 1)],
        },
        new("sobre", "Sobre", "", TraitCategory.Connaissance),
    ];

    /// <summary>Vérifie les noms, l'absence de doublon et le tri.</summary>
    [Fact]
    public void List_NommeEtTrieLesContextes()
        => RollContexts.List(Actions, Traits).Should().Equal(
            new RollContextOption("attaque", "Attaque"),
            new RollContextOption("attaque_melee", "Attaque mêlée"),
            new RollContextOption("attaque_mentale", "attaque mentale"),
            new RollContextOption("defense", "Défense"));

    /// <summary>Vérifie le résumé, vide puis dans l'ordre proposé.</summary>
    [Fact]
    public void Summary_SuitLOrdreProposeOuInviteAChoisir()
    {
        var options = RollContexts.List(Actions, Traits);

        RollContexts.Summary(options, new HashSet<string>()).Should().Be("Aucun jet choisi");
        RollContexts.Summary(options, new HashSet<string> { "defense", "attaque" }).Should().Be("Attaque, Défense");
    }
}
