using FluentAssertions;
using Sts.Api.Tests.Reference;
using Sts.Domain.Content.Models;
using Sts.Domain.DataSource;
using Xunit;

namespace Sts.Api.Tests.Admin;

/// <summary>
/// L'admin modifie une copie, puis renvoie l'élément entier : tout champ oublié par la copie serait effacé en base.
/// </summary>
public class ReferenceCopyTests
{
    /// <summary>Aucun élément du fichier livré ne perd quoi que ce soit.</summary>
    [Fact]
    public void Copy_ToutLeFichier_NePerdRien()
    {
        var data = TemporaryDatabase.ReferenceData;

        var copy = new DataModel
        {
            Characteristics = data.Characteristics.ConvertAll(ReferenceJson.Copy),
            ActionTypes = data.ActionTypes.ConvertAll(ReferenceJson.Copy),
            Actions = data.Actions.ConvertAll(ReferenceJson.Copy),
            Traits = data.Traits.ConvertAll(ReferenceJson.Copy),
            Jobs = data.Jobs.ConvertAll(ReferenceJson.Copy),
            Abilities = data.Abilities.ConvertAll(ReferenceJson.Copy),
        };

        ReferenceJson.Serialize(copy).Should().Be(TemporaryDatabase.ReferenceText);
    }

    /// <summary>Modifier la copie d'un trait ne touche pas à l'original, conditions comprises.</summary>
    [Fact]
    public void Copy_EstIndependante()
    {
        var trait = new TraitData
        {
            Id = "t",
            Name = "Trait",
            Effects = [new() { Type = "BonusSuccess", When = new() { Type = "attaque", Values = new() { ["distance"] = "contact" } } }],
        };

        var copy = ReferenceJson.Copy(trait);
        copy.Name = "Autre";
        copy.Should().BeEquivalentTo(trait, options => options.Excluding(item => item.Name));
        copy.Effects[0].When!.Values!["distance"] = "a_distance";

        trait.Effects[0].When!.Values!["distance"].Should().Be("contact");
    }
}
