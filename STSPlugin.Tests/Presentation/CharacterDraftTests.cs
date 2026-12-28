using System;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests du brouillon de l'onglet Aperçu.</summary>
public sealed class CharacterDraftTests
{
    /// <summary>Un brouillon neuf reprend la fiche et n'est pas modifié.</summary>
    [Fact]
    public void Nouveau_ReprendLaFiche()
    {
        var draft = new CharacterDraft(NewCharacter());

        draft.Name.Should().Be("Aldric");
        draft.Histoire.Should().Be("Armurier.");
        draft.Race.Should().Be(CharacterRace.Viera);
        draft.JobId.Should().Be("machiniste");
        draft.RankKey.Should().Be(RankKey.Veteran);
        draft.ReputationLevel.Should().Be(6);
        draft.SkillPoints.Should().Be(10);
        draft.IsModified.Should().BeFalse();
        draft.CanSave.Should().BeTrue();
    }

    /// <summary>Chaque champ change l'état du brouillon, et revenir à la valeur l'annule.</summary>
    [Fact]
    public void IsModified_SuitChaqueChamp()
    {
        AssertModified(draft => draft.Name = "Autre", draft => draft.Name = "Aldric");
        AssertModified(draft => draft.Histoire = "", draft => draft.Histoire = "Armurier.");
        AssertModified(draft => draft.Race = CharacterRace.Hyur, draft => draft.Race = CharacterRace.Viera);
        AssertModified(draft => draft.JobId = null, draft => draft.JobId = "machiniste");
        AssertModified(draft => draft.RankKey = RankKey.Mentor, draft => draft.RankKey = RankKey.Veteran);
        AssertModified(draft => draft.ReputationLevel = 7, draft => draft.ReputationLevel = 6);
        AssertModified(draft => draft.SkillPoints = 11, draft => draft.SkillPoints = 10);
        AssertModified(draft => draft.Credits = 4, draft => draft.Credits = 0);
    }

    /// <summary>Un nom vide ne peut pas être enregistré, et les espaces autour ne comptent pas.</summary>
    [Fact]
    public void Nom_VideOuEntoureDEspaces()
    {
        var draft = new CharacterDraft(NewCharacter()) { Name = "  " };
        draft.CanSave.Should().BeFalse();

        draft.Name = " Aldric ";
        draft.IsModified.Should().BeFalse();
    }

    /// <summary>Seuls les champs modifiés sont écrits : le reste vient d'une synchronisation récente.</summary>
    [Fact]
    public void CreatePatch_EcritSeulementLesChampsModifies()
    {
        var draft = new CharacterDraft(NewCharacter()) { Name = " Aldric Vauquelin ", RankKey = RankKey.Mentor };
        var synchronized = NewCharacter();
        synchronized.Histoire = "Changée sur le site.";
        synchronized.SkillPoints = 20;

        draft.CreatePatch()(synchronized);

        synchronized.Name.Should().Be("Aldric Vauquelin");
        synchronized.RankKey.Should().Be(RankKey.Mentor);
        synchronized.Histoire.Should().Be("Changée sur le site.");
        synchronized.SkillPoints.Should().Be(20);
    }

    /// <summary>Tous les champs modifiés sont écrits.</summary>
    [Fact]
    public void CreatePatch_EcritTousLesChampsModifies()
    {
        var draft = new CharacterDraft(NewCharacter())
        {
            Histoire = "Nouvelle.",
            Race = CharacterRace.AuRa,
            JobId = null,
            ReputationLevel = -1,
            SkillPoints = 3,
        };
        var target = NewCharacter();

        draft.CreatePatch()(target);

        target.Histoire.Should().Be("Nouvelle.");
        target.Race.Should().Be(CharacterRace.AuRa);
        target.JobId.Should().BeNull();
        target.ReputationLevel.Should().Be(-1);
        target.SkillPoints.Should().Be(3);
        target.Name.Should().Be("Aldric");
    }

    /// <summary>Une saisie faite après le clic sur Enregistrer ne change pas ce qui part.</summary>
    [Fact]
    public void CreatePatch_IgnoreLesSaisiesSuivantes()
    {
        var draft = new CharacterDraft(NewCharacter()) { Name = "Premier" };
        var patch = draft.CreatePatch();
        draft.Name = "Second";
        draft.SkillPoints = 99;
        var target = NewCharacter();

        patch(target);

        target.Name.Should().Be("Premier");
        target.SkillPoints.Should().Be(10);
    }

    /// <summary>Une synchronisation met à jour les champs intacts et garde la saisie.</summary>
    [Fact]
    public void Refresh_GardeLaSaisieEtReprendLeReste()
    {
        var draft = new CharacterDraft(NewCharacter()) { Name = "Autre" };
        var synchronized = NewCharacter();
        synchronized.Histoire = "Changée sur le site.";

        draft.Refresh(synchronized);

        draft.Name.Should().Be("Autre");
        draft.Histoire.Should().Be("Changée sur le site.");
        draft.IsModified.Should().BeTrue();
    }

    /// <summary>Le brouillon est relu à chaque image : une espace en cours de frappe doit rester.</summary>
    [Fact]
    public void Refresh_SansChangement_NEffacePasLaFrappe()
    {
        var draft = new CharacterDraft(NewCharacter()) { Name = "Aldric " };

        draft.Refresh(NewCharacter());

        draft.Name.Should().Be("Aldric ");
    }

    /// <summary>Après l'enregistrement, le brouillon n'est plus modifié.</summary>
    [Fact]
    public void Refresh_ApresEnregistrement_NEstPlusModifie()
    {
        var draft = new CharacterDraft(NewCharacter()) { Name = "Autre ", SkillPoints = 12 };
        var saved = NewCharacter();
        draft.CreatePatch()(saved);

        draft.Refresh(saved);

        draft.IsModified.Should().BeFalse();
    }

    /// <summary>Annuler revient à la dernière fiche connue.</summary>
    [Fact]
    public void Reset_RevientALaFiche()
    {
        var draft = new CharacterDraft(NewCharacter()) { Name = "", JobId = null };
        var synchronized = NewCharacter();
        synchronized.Name = "Renommé sur le site";
        draft.Refresh(synchronized);

        draft.Reset();

        draft.IsModified.Should().BeFalse();
        draft.Name.Should().Be("Renommé sur le site");
        draft.JobId.Should().Be("machiniste");
    }

    private static void AssertModified(Action<CharacterDraft> change, Action<CharacterDraft> revert)
    {
        var draft = new CharacterDraft(NewCharacter());
        change(draft);
        draft.IsModified.Should().BeTrue();
        revert(draft);
        draft.IsModified.Should().BeFalse();
    }

    private static Character NewCharacter() => new()
    {
        Name = "Aldric",
        Histoire = "Armurier.",
        Race = CharacterRace.Viera,
        JobId = "machiniste",
        RankKey = RankKey.Veteran,
        ReputationLevel = 6,
        SkillPoints = 10,
    };
}
