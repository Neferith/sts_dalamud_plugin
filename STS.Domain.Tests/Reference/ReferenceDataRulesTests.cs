using FluentAssertions;
using Sts.Domain.Content.UseCases;
using Sts.Domain.DataSource;
using Xunit;

namespace STS.Domain.Tests.Reference;

/// <summary>Tests des contrôles sur les données de référence.</summary>
public class ReferenceDataRulesTests
{
    /// <summary>Des données cohérentes passent.</summary>
    [Fact]
    public void FindProblems_DonneesCoherentes_Aucun()
        => ReferenceDataRules.FindProblems(ReferenceTestData.Build()).Should().BeEmpty();

    /// <summary>Un trait peut viser un milieu, seul ou avec un type d'action.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("attaque")]
    public void FindProblems_TraitSurUnMilieu_Aucun(string? typeId)
    {
        var data = ReferenceTestData.Build();
        data.Characteristics.Add(new() { Id = "milieu", Name = "Milieu", PerEvent = true, Values = [new() { Id = "mer", Name = "Mer" }] });
        data.Traits[0].Effects[0].When = new() { Type = typeId, Values = new() { ["milieu"] = "mer" } };

        ReferenceDataRules.FindProblems(data).Should().BeEmpty();
    }

    /// <summary>Une erreur à la fois, avec l'élément et le motif attendus.</summary>
    public static TheoryData<string, Action<DataModel>> Errors => new()
    {
        { "action « Attaque mêlée » : « Distance » n'a pas de valeur « lune »", data => data.Actions[0].Details!.Values!["distance"] = "lune" },
        { "action « Attaque mêlée » : « Discrétion » n'a pas de caractéristique « Distance »", data => data.Actions[0].Details!.Type = "discretion" },
        { "action « Attaque mêlée » : type d'action absent", data => data.Actions[0].Details!.Type = null },
        { "action « Attaque mêlée » : prérequis inconnu « Bouclier »", data => data.Actions[0].Requirements = ["Bouclier"] },
        { "trait « Archer » : type inconnu « danse »", data => data.Traits[0].Effects[0].When!.Type = "danse" },
        { "trait « Archer » : type inconnu « danse »", data => data.Traits[0].Effects[0].Unless = new() { Type = "danse" } },
        { "trait « Archer » : l'exception « sauf » écarte tous les jets visés", data => data.Traits[0].Effects[0].Unless = new() },
        { "trait « Archer » : l'exception « sauf » écarte tous les jets visés", data => data.Traits[0].Effects[0].Unless = new() { Type = "attaque" } },
        { "trait « Archer » : l'exception « sauf » écarte tous les jets visés", data => data.Traits[0].Effects[0].Unless = data.Traits[0].Effects[0].When },
        { "trait « Archer » : champ inconnu « cible »", data => data.Traits[0].Effects[0].When!.UnknownFields = new() { ["cible"] = default } },
        { "trait « Archer » : effet inconnu « Magie »", data => data.Traits[0].Effects[0].Type = "Magie" },
        { "trait « Archer » : mode de jet absent ou inconnu", data => data.Traits[0].Effects[0].Type = "RollMode" },
        { "trait « Archer » : catégorie inconnue « Tank »", data => data.Traits[0].Category = "Tank" },
        { "trait « Archer » : limite d'usage par « Saison » inconnue", data => data.Traits[0].UsageLimit!.Per = "Saison" },
        { "trait « Archer » : limite d'usage sans nombre d'utilisations", data => data.Traits[0].UsageLimit!.Count = 0 },
        { "trait « Archer » : champ inconnu « duree »", data => data.Traits[0].UnknownFields = new() { ["duree"] = default } },
        { "trait « Archer » : champ inconnu « duree »", data => data.Traits[0].Activation!.UnknownFields = new() { ["duree"] = default } },
        { "trait « Archer » : champ inconnu « duree »", data => data.Traits[0].Effects[0].UnknownFields = new() { ["duree"] = default } },
        { "trait « Archer » : déclaration inconnue « Rituel »", data => data.Traits[0].Activation!.Mode = "Rituel" },
        { "trait « Archer » : moment inconnu « Demain »", data => data.Traits[0].Effects[0].Trigger = "Demain" },
        { "trait « Archer » : moment « OnZero » impossible pour « Rerolls »", data => { data.Traits[0].Effects[0].Type = "Rerolls"; data.Traits[0].Effects[0].Trigger = "OnZero"; } },
        { "trait « Archer » : type d'action d'origine absent ou inconnu", data => { data.Traits[0].Effects[0].Type = "BonusesOf"; data.Traits[0].Effects[0].From = "danse"; } },
        { "trait « Archer » : moment « Always » impossible pour « ReplacementDie »", data => { data.Traits[0].Effects[0].Type = "ReplacementDie"; data.Traits[0].Effects[0].Value = 3; } },
        { "trait « Archer » : un dé de remplacement doit avoir au moins 2 faces", data => { data.Traits[0].Effects[0].Type = "ReplacementDie"; data.Traits[0].Effects[0].Trigger = "OnFailure"; } },
        { "trait « Archer » : un effet de palier doit avoir une valeur négative", data => data.Traits[0].Effects[0].Type = "Threshold" },
        { "trait « Archer » : posture sans libellé", data => data.Traits[0].Activation!.Label = " " },
        { "trait « Archer » : effet au repos sur un trait sans posture", data => { data.Traits[0].Activation = null; data.Traits[0].Effects[0].WhenInactive = true; } },
        { "compétence « Arc » : limite d'usage par « Saison » inconnue", data => data.Abilities[0].Levels[0].UsageLimit!.Per = "Saison" },
        { "trait « Archer » : job inconnu « mage »", data => data.Traits[0].RequiredJobIds = ["mage"] },
        { "trait « Archer » : « requiredJobId » est remplacé par « requiredJobIds »", data => data.Traits[0].RequiredJobId = "barde" },
        { "job « Barde » : arme inconnue « lance »", data => data.Jobs[0].PrimaryWeaponId = "lance" },
        { "job « Barde » : arme inconnue « arc »", data => data.Abilities[0].Category = "Job" },
        { "compétence « Arc » : catégorie inconnue « Arme »", data => { data.Abilities[0].Category = "Arme"; data.Jobs.Clear(); data.Traits.Clear(); } },
        { "compétence « Arc » : aucun niveau", data => data.Abilities[0].Levels = [] },
        { "caractéristique « Distance » : aucune valeur", data => { data.Characteristics[0].Values = []; data.Actions.Clear(); data.Traits.Clear(); } },
        { "caractéristique « Distance » : valeur « contact » en double", data => data.Characteristics[0].Values.Add(new() { Id = "contact", Name = "Bis" }) },
        { "caractéristique « Distance » : valeur sans identifiant ou sans nom", data => data.Characteristics[0].Values.Add(new() { Id = "loin" }) },
        { "type d'action « Attaque » : caractéristique inconnue « degats »", data => data.ActionTypes[0].Characteristics.Add(new() { Id = "degats" }) },
        { "type d'action « Attaque » : caractéristique « distance » en double", data => data.ActionTypes[0].Characteristics.Add(new() { Id = "distance" }) },
        { "type d'action « Attaque » : « Distance » n'a pas de valeur « lune »", data => data.ActionTypes[0].Characteristics[0].DefaultValue = "lune" },
        { "type d'action « Attaque » : prérequis inconnu « Bouclier »", data => data.ActionTypes[0].Requirements = ["Bouclier"] },
        { "type d'action « Attaque » : « Distance » se choisit au début de l'event", data => { data.Characteristics[0].PerEvent = true; data.Actions.Clear(); } },
        { "action « Attaque mêlée » : « Milieu » se choisit au début de l'event", data => { data.Characteristics.Add(new() { Id = "milieu", Name = "Milieu", PerEvent = true, Values = [new() { Id = "mer", Name = "Mer" }] }); data.Actions[0].Details!.Values!["milieu"] = "mer"; } },
        { "job « barde » : nom absent", data => data.Jobs[0].Name = " " },
        { "job « Nouveau » : identifiant absent", data => data.Jobs.Add(new() { Name = "Nouveau" }) },
        { "job « Bis » : identifiant « barde » en double", data => data.Jobs.Add(new() { Id = "barde", Name = "Bis" }) },
    };

    /// <summary>Chaque erreur est signalée, sans en inventer d'autre.</summary>
    [Theory]
    [MemberData(nameof(Errors))]
    public void FindProblems_Erreur_DonneElementEtMotif(string expected, Action<DataModel> breakData)
    {
        var data = ReferenceTestData.Build();
        breakData(data);

        ReferenceDataRules.FindProblems(data).Should().Equal(expected);
    }

    /// <summary>Une exception qui laisse passer des jets est acceptée.</summary>
    [Fact]
    public void FindProblems_ExceptionPartielle_Acceptee()
    {
        var data = ReferenceTestData.Build();
        var effect = data.Traits[0].Effects[0];
        effect.When!.Values = null;
        effect.Unless = new() { Values = new() { ["distance"] = "contact" } };

        ReferenceDataRules.FindProblems(data).Should().BeEmpty();
    }

    /// <summary>Une action au format 25.5 n'a que des contextes : elle reste acceptée.</summary>
    [Fact]
    public void FindProblems_ActionSansDetails_Acceptee()
    {
        var data = ReferenceTestData.Build();
        data.Actions[0].Details = null;

        ReferenceDataRules.FindProblems(data).Should().BeEmpty();
    }
}
