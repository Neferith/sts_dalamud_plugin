using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Resources;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>
/// Tests de la logique pure des participants (lot 8.2) : lignes de la colonne
/// « Enregistrés » (joueur local toujours présent, compté dans N) et filtrage des
/// candidats de la colonne « Ajouter » (déjà choisis exclus, recherche sans accents).
/// </summary>
public sealed class ParticipantsModelTests
{
    private static Speaker S(string name, string? world = "Ragnarok") => new(name, world);

    // ---------------------------------------------------------------- Colonne « Enregistrés »

    [Fact]
    public void EnrolledRows_LocalPresentDansLaListe_PremiereLigneSansDoublon()
    {
        var local = S("Aria Volte");
        var participants = new List<Speaker> { local, S("Bruno Dag", "Lich") };

        var rows = ParticipantsModel.BuildEnrolledRows(participants, local);

        // Le joueur local est compté UNE seule fois dans N, même s'il est dans la liste.
        rows.Should().HaveCount(2);
        rows[0].IsLocal.Should().BeTrue();
        rows[0].CanRemove.Should().BeFalse();
        rows[0].DisplayName.Should().Contain("Aria Volte").And.Contain(Strings.LocalPlayerTag);
        rows[0].World.Should().Be("Ragnarok");
        rows[1].DisplayName.Should().Be("Bruno Dag");
        rows[1].CanRemove.Should().BeTrue();
        rows[1].Speaker.Should().BeSameAs(participants[1]);
    }

    [Fact]
    public void EnrolledRows_LocalAbsentDeLaListe_LigneQuandMemeCompteeDansN()
    {
        var local = S("Aria Volte");

        var rows = ParticipantsModel.BuildEnrolledRows([S("Bruno Dag", "Lich")], local);

        rows.Should().HaveCount(2);
        rows[0].IsLocal.Should().BeTrue();
        rows[0].Speaker.Should().BeSameAs(local);
        rows[1].DisplayName.Should().Be("Bruno Dag");
    }

    [Fact]
    public void EnrolledRows_LocalInconnu_HorsConnexion_LigneVousQuandMeme()
    {
        // Hors connexion : GetLocalPlayerSpeaker renvoie un nom vide.
        var rows = ParticipantsModel.BuildEnrolledRows([S("Bruno Dag", "Lich")], new Speaker(string.Empty, null));

        rows.Should().HaveCount(2);
        rows[0].IsLocal.Should().BeTrue();
        rows[0].CanRemove.Should().BeFalse();
        rows[0].DisplayName.Should().Be(Strings.LocalPlayerUnknownLabel);

        // Null (défensif) : la ligne reste présente.
        var rowsNull = ParticipantsModel.BuildEnrolledRows([], null);
        rowsNull.Should().ContainSingle();
        rowsNull[0].DisplayName.Should().Be(Strings.LocalPlayerUnknownLabel);
        rowsNull[0].CanRemove.Should().BeFalse();
    }

    [Fact]
    public void EnrolledRows_ListeVide_SeuleLaLigneLocale()
    {
        var rows = ParticipantsModel.BuildEnrolledRows([], S("Aria Volte"));

        rows.Should().ContainSingle();
        rows[0].IsLocal.Should().BeTrue();
    }

    // ---------------------------------------------------------------- Colonne « Ajouter »

    [Fact]
    public void SpokenCandidates_DejaChoisis_Exclus()
    {
        var chosen = new List<Speaker> { S("Aria Volte") };
        var candidates = new List<Speaker>
        {
            S("Aria Volte"),              // même nom, même monde : exclue
            S("Aria Volte", "Lich"),      // même nom, autre monde connu : conservée
            S("Bruno Dag", "Lich"),
        };

        var result = ParticipantsModel.FilterSpokenCandidates(candidates, chosen, "");

        result.Should().HaveCount(2);
        result.Should().ContainSingle(r => r.Name == "Bruno Dag");
        result.Should().ContainSingle(r => r.Name == "Aria Volte" && r.World == "Lich");
    }

    [Fact]
    public void SpokenCandidates_DejaChoisiMondeInconnu_ExcluParNomSeul()
    {
        var chosen = new List<Speaker> { S("Aria Volte") };

        ParticipantsModel.FilterSpokenCandidates([S("Aria Volte", null)], chosen, "")
            .Should().BeEmpty();
    }

    [Fact]
    public void SpokenCandidates_Recherche_SansAccentsNiCasse()
    {
        var candidates = new List<Speaker> { S("Élodie Brasseur", "Lich"), S("Bruno Dag", "Lich") };

        ParticipantsModel.FilterSpokenCandidates(candidates, [], "elodie")
            .Should().ContainSingle(r => r.Name == "Élodie Brasseur");
        ParticipantsModel.FilterSpokenCandidates(candidates, [], "ÉLODIE")
            .Should().ContainSingle(r => r.Name == "Élodie Brasseur");
        ParticipantsModel.FilterSpokenCandidates(candidates, [], "zzz")
            .Should().BeEmpty();
    }

    [Fact]
    public void SpokenCandidates_Recherche_SurLeMondeAussi()
    {
        var candidates = new List<Speaker> { S("Élodie Brasseur", "Lich"), S("Bruno Dag", "Ragnarok") };

        ParticipantsModel.FilterSpokenCandidates(candidates, [], "ragnarok")
            .Should().ContainSingle(r => r.Name == "Bruno Dag");
    }
}
