using FluentAssertions;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using SceneLog.Domain.Reading;
using Xunit;

namespace SceneLog.Tests.Reading;

/// <summary>
/// Tests de la règle de texte des lignes de la fenêtre de lecture (lot 8.3) :
/// parole « Nom : texte », emote « Nom texte », émote standard et /random (texte
/// seul, « Nom — » plié si absent), jet STS « Nom — texte », locuteur null, alias
/// remplacés dans le nom ET dans le texte, raison des lignes masquées.
/// </summary>
public sealed class SceneRowTextTests
{
    private static readonly Speaker Aria = new("Aria Volte", "Ragnarok");
    private static readonly Speaker Bruno = new("Bruno Dag", "Lich");
    private static readonly DateTimeOffset T0 = new(2026, 12, 20, 20, 48, 0, TimeSpan.Zero);

    private static Scene SceneWith(params Speaker[] speakers)
        => new() { Speakers = speakers.ToList() };

    private static SceneDisplayRow Row(
        SceneChannel channel,
        Speaker? speaker,
        string text,
        bool hidden = false,
        HiddenReason? reason = null)
        => new(
            PositionId: 1,
            IsHidden: hidden,
            Reason: reason,
            At: T0,
            Channel: channel,
            DisplayName: speaker?.Name ?? "",
            Text: text,
            IsPlaceChange: false,
            SourceIds: [1],
            Speaker: speaker);

    private static AliasReplacer Replacer(Scene scene, params Speaker[] extra)
        => new(scene, scene.Speakers.Concat(extra), includeWorld: false);

    [Fact]
    public void Parole_NomPuisDeuxPointsPuisTexte()
    {
        var scene = SceneWith(Aria);
        var row = Row(SceneChannel.Say, Aria, "Bonjour !");

        var result = SceneRowText.Format(scene, row, Replacer(scene, Aria));

        result.Text.Should().Be("Aria Volte : Bonjour !");
        result.NamePrefix.Should().Be("Aria Volte");
        result.Reason.Should().BeNull();
    }

    [Fact]
    public void Emote_NomColléAuTexte()
    {
        var scene = SceneWith(Aria);
        var row = Row(SceneChannel.Emote, Aria, " pose sa lanterne");

        var result = SceneRowText.Format(scene, row, Replacer(scene, Aria));

        result.Text.Should().Be("Aria Volte pose sa lanterne");
        result.NamePrefix.Should().Be("Aria Volte");
    }

    [Fact]
    public void Emote_SansEspaceDeTete_EspaceAjoutee()
    {
        // TextSanitizer retire l'espace de tête à la capture : le texte peut ne pas
        // commencer par une espace. Comme EmoteText dans MarkdownRender, on l'ajoute.
        var scene = SceneWith(Aria);
        var row = Row(SceneChannel.Emote, Aria, "pose sa lanterne");

        var result = SceneRowText.Format(scene, row, Replacer(scene, Aria));

        result.Text.Should().Be("Aria Volte pose sa lanterne");
        result.NamePrefix.Should().Be("Aria Volte");
    }

    [Fact]
    public void Emote_AvecEspaceDeTete_PasDeDoubleEspace()
    {
        var scene = SceneWith(Aria);
        var row = Row(SceneChannel.Emote, Aria, " pose sa lanterne");

        var result = SceneRowText.Format(scene, row, Replacer(scene, Aria));

        result.Text.Should().NotContain("  "); // pas de double espace
    }

    [Fact]
    public void EmoteStandard_NomDansLeTexte_TexteSeul()
    {
        var scene = SceneWith(Aria);
        var row = Row(SceneChannel.StandardEmote, Aria, "Aria Volte sourit.");

        var result = SceneRowText.Format(scene, row, Replacer(scene, Aria));

        result.Text.Should().Be("Aria Volte sourit.");
        result.NamePrefix.Should().BeNull();
    }

    [Fact]
    public void EmoteStandard_SansNomDansLeTexte_PrefixePlie()
    {
        var scene = SceneWith(Aria);
        var row = Row(SceneChannel.StandardEmote, Aria, "Vous affichez un sourire vicieux.");

        var result = SceneRowText.Format(scene, row, Replacer(scene, Aria));

        result.Text.Should().Be("Aria Volte — Vous affichez un sourire vicieux.");
        result.NamePrefix.Should().BeNull();
    }

    [Fact]
    public void Random_PrefixePlieSiLeNomEstAbsent()
    {
        var scene = SceneWith(Aria);
        var row = Row(SceneChannel.Random, Aria, "Vous jetez les dés et obtenez 832!");

        var result = SceneRowText.Format(scene, row, Replacer(scene, Aria));

        result.Text.Should().Be("Aria Volte — Vous jetez les dés et obtenez 832!");
    }

    [Fact]
    public void JetSts_NomPuisTiretPuisTexte()
    {
        var scene = SceneWith(Aria);
        var row = Row(SceneChannel.Say, Aria, "[STS] Jet de dés : 42");

        var result = SceneRowText.Format(scene, row, Replacer(scene, Aria));

        result.Text.Should().Be("Aria Volte — [STS] Jet de dés : 42");
        result.NamePrefix.Should().Be("Aria Volte");
    }

    [Fact]
    public void LocuteurNull_TexteSeulSansNomVide()
    {
        var scene = SceneWith();
        var row = Row(SceneChannel.Say, null, "Un bruit au loin.");

        var result = SceneRowText.Format(scene, row, Replacer(scene));

        result.Text.Should().Be("Un bruit au loin.");
        result.NamePrefix.Should().BeNull();
    }

    [Fact]
    public void Alias_RemplaceLeNomEtAussiLeTexte()
    {
        var scene = SceneWith(Aria, Bruno);
        scene.Aliases[Aria.Key] = "Aria";
        // Bruno parle, mais cite Aria Volte dans son texte : l'alias s'applique aussi là.
        var row = Row(SceneChannel.Say, Bruno, "Aria Volte arrive.");

        var result = SceneRowText.Format(scene, row, Replacer(scene, Aria, Bruno));

        result.Text.Should().Be("Bruno Dag : Aria arrive.");
        result.NamePrefix.Should().Be("Bruno Dag");
    }

    [Fact]
    public void Alias_DuLocuteur_RemplaceLePrefixe()
    {
        var scene = SceneWith(Aria);
        scene.Aliases[Aria.Key] = "Aria";
        var row = Row(SceneChannel.Say, Aria, "Bonjour !");

        var result = SceneRowText.Format(scene, row, Replacer(scene, Aria));

        result.Text.Should().Be("Aria : Bonjour !");
        result.NamePrefix.Should().Be("Aria");
    }

    [Fact]
    public void LigneMasquee_RaisonPortee()
    {
        var scene = SceneWith(Aria);
        var row = Row(SceneChannel.Say, Aria, "texte brut", hidden: true, reason: HiddenReason.Manual);

        var result = SceneRowText.Format(scene, row, Replacer(scene, Aria));

        result.Reason.Should().Be(HiddenReason.Manual);
    }

    // ---------------------------------------------------------------- Compteur de lignes masquées

    [Fact]
    public void CountHidden_CompteLesLignesMasquees()
    {
        var visible = Row(SceneChannel.Say, Aria, "visible");
        var hidden = Row(SceneChannel.Say, Aria, "masquée", hidden: true, reason: HiddenReason.Manual);
        var rows = new List<SceneDisplayRow> { visible, hidden, hidden with { PositionId = 2 } };

        SceneReading.CountHidden(rows).Should().Be(2);
        SceneReading.CountHidden([]).Should().Be(0);
    }

    // ---------------------------------------------------------------- Recherche dans le texte AFFICHÉ (retouche 8.3)

    [Fact]
    public void FilterRows_RechercheDansLeTexteAffiche_AliasCompris()
    {
        var scene = SceneWith(Aria);
        scene.Aliases[Aria.Key] = "Ysolde";
        var row = Row(SceneChannel.Say, Aria, "Bonjour !");
        var rows = new List<SceneDisplayRow> { row };
        var replacer = Replacer(scene, Aria);

        // Le sélecteur compose le texte AFFICHÉ (alias compris), comme la fenêtre.
        Func<SceneDisplayRow, string> displayed = r => SceneRowText.Format(scene, r, replacer).Text;

        // La recherche trouve ce que le joueur VOIT (l'alias)...
        SceneReading.FilterRows(rows, "ysolde", displayed).Should().ContainSingle();
        // ...et ne trouve plus le vrai nom, absent du texte affiché.
        SceneReading.FilterRows(rows, "aria volte", displayed).Should().BeEmpty();
    }
}
