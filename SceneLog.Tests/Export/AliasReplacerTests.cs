using FluentAssertions;
using SceneLog.Domain.Export;
using SceneLog.Domain.Models;
using Xunit;

namespace SceneLog.Tests.Export;

/// <summary>
/// Tests du remplacement d'alias à l'export (lot 7.1) : confidentialité du vrai nom,
/// « Nom@Monde » remplacé en entier, homonymes, passage unique sur des mots entiers.
/// </summary>
public sealed class AliasReplacerTests
{
    private static readonly Speaker Aria = new("Aria Volte", "Ragnarok");
    private static readonly Speaker Bram = new("Bram Keld", "Lich");

    private static Scene SceneWith(params (string Key, string Alias)[] aliases)
    {
        var scene = new Scene { Id = Guid.NewGuid(), Title = "T" };
        foreach (var (key, alias) in aliases)
            scene.Aliases[key] = alias;
        return scene;
    }

    private static AliasReplacer Replacer(Scene scene, params Speaker[] known)
        => new(scene, known, includeWorld: false);

    private static AliasReplacer Replacer(Scene scene, bool includeWorld, params Speaker[] known)
        => new(scene, known, includeWorld);

    [Fact]
    public void Alias_RemplaceLeNomDansLeTexte()
    {
        var r = Replacer(SceneWith(("Aria Volte@Ragnarok", "Aria")), Aria);

        r.Apply("Aria Volte arrive.", Aria).Should().Be("Aria arrive.");
    }

    [Fact]
    public void Alias_RemplaceLeNomDUnePersonneCiteeParUneAutre()
    {
        // Une emote de Bram cite Aria : le vrai nom d'Aria ne doit pas rester.
        var r = Replacer(SceneWith(("Aria Volte@Ragnarok", "Aria")), Aria, Bram);

        r.Apply("Bram Keld caresse Aria Volte.", Bram).Should().Be("Bram Keld caresse Aria.");
    }

    [Fact]
    public void NomCompletAvecMonde_RemplaceEnEntier()
    {
        var r = Replacer(SceneWith(("Aria Volte@Ragnarok", "Aria")), Aria);

        var result = r.Apply("Merci Aria Volte@Ragnarok !", Bram);

        result.Should().Be("Merci Aria !");
        result.Should().NotContain("Ragnarok");
    }

    [Fact]
    public void SansAlias_SansIncludeWorld_NomMonde_DevientNom()
    {
        var r = Replacer(SceneWith(), Bram);

        r.Apply("Bram Keld@Lich salue.", Aria).Should().Be("Bram Keld salue.");
    }

    [Fact]
    public void SansAlias_AvecIncludeWorld_NomMonde_ResteEntier()
    {
        var r = Replacer(SceneWith(), includeWorld: true, Bram);

        r.Apply("Bram Keld@Lich salue.", Aria).Should().Be("Bram Keld@Lich salue.");
    }

    [Fact]
    public void PersonneInconnue_NomMonde_Inchange()
    {
        var r = Replacer(SceneWith());

        r.Apply("Inconnu@Monde salue.", Aria).Should().Be("Inconnu@Monde salue.");
    }

    [Fact]
    public void DeuxHomonymes_MondeDansLeTexte_UtiliseLeMonde()
    {
        var ariaR = new Speaker("Aria Volte", "Ragnarok");
        var ariaL = new Speaker("Aria Volte", "Lich");
        var scene = SceneWith(("Aria Volte@Ragnarok", "Aria R"), ("Aria Volte@Lich", "Aria L"));
        var r = Replacer(scene, ariaR, ariaL);

        r.Apply("Aria Volte@Lich salue Aria Volte@Ragnarok.", Bram)
            .Should().Be("Aria L salue Aria R.");
    }

    [Fact]
    public void DeuxHomonymes_SansMonde_UtiliseLeLocuteurDeLaLigne()
    {
        var ariaR = new Speaker("Aria Volte", "Ragnarok");
        var ariaL = new Speaker("Aria Volte", "Lich");
        var scene = SceneWith(("Aria Volte@Ragnarok", "Aria R"), ("Aria Volte@Lich", "Aria L"));
        var r = Replacer(scene, ariaR, ariaL);

        r.Apply("Aria Volte salue.", ariaL).Should().Be("Aria L salue.");
        r.Apply("Aria Volte salue.", ariaR).Should().Be("Aria R salue.");
    }

    [Fact]
    public void DeuxHomonymes_SansMonde_NiLocuteur_PrendUnAliasPlutotQueLeVraiNom()
    {
        var ariaR = new Speaker("Aria Volte", "Ragnarok");
        var ariaL = new Speaker("Aria Volte", "Lich");
        var scene = SceneWith(("Aria Volte@Ragnarok", "Aria R"), ("Aria Volte@Lich", "Aria L"));
        var r = Replacer(scene, ariaR, ariaL);

        var result = r.Apply("Aria Volte salue.", Bram);

        result.Should().NotContain("Aria Volte");
        result.Should().BeOneOf("Aria R salue.", "Aria L salue.");
    }

    [Fact]
    public void AliasContenantUnAutreNom_PasDeDoubleRemplacement()
    {
        // L'alias de Zoe est « Bram Keld », qui est aussi le nom réel d'une autre
        // personne ayant l'alias « Bram » : le passage unique ne doit pas re-remplacer.
        var zoe = new Speaker("Zoe Amar", "MondeA");
        var bram = new Speaker("Bram Keld", "MondeB");
        var scene = SceneWith(("Zoe Amar@MondeA", "Bram Keld"), ("Bram Keld@MondeB", "Bram"));
        var r = Replacer(scene, zoe, bram);

        r.Apply("Zoe Amar arrive.", zoe).Should().Be("Bram Keld arrive.");
    }

    [Fact]
    public void PrenomSeul_NonRemplace()
    {
        var r = Replacer(SceneWith(("Aria Volte@Ragnarok", "Aria")), Aria);

        r.Apply("Aria arrive.", Bram).Should().Be("Aria arrive.");
    }

    [Fact]
    public void MotsEntiers_NomPartielNonRemplace()
    {
        var r = Replacer(SceneWith(("Aria Volte@Ragnarok", "Aria")), Aria);

        r.Apply("Aria Volteux arrive.", Bram).Should().Be("Aria Volteux arrive.");
        r.Apply("Xaria Volte arrive.", Bram).Should().Be("Xaria Volte arrive.");
    }

    [Fact]
    public void SansAlias_SansIncludeWorld_NomSeulDansLeTexte_Inchange()
    {
        // Pas d'alias : le nom seul n'a rien à cacher, il reste tel quel.
        var r = Replacer(SceneWith(), Bram);

        r.Apply("Bram Keld salue.", Aria).Should().Be("Bram Keld salue.");
    }

    [Fact]
    public void MondeInconnu_AvecAlias_RemplaceLeToutMondeCompris()
    {
        // Le monde dans le texte n'est pas celui connu (monde absent ou déduit par
        // défaut à la capture) : le vrai nom ne doit pas rester dans l'export.
        var r = Replacer(SceneWith(("Aria Volte@Ragnarok", "Aria")), Aria);

        var result = r.Apply("Aria Volte@MondeInconnu arrive.", Bram);

        result.Should().Be("Aria arrive.");
        result.Should().NotContain("Aria Volte");
        result.Should().NotContain("MondeInconnu");
    }

    [Fact]
    public void PersonneConnueSansMonde_MondeDansLeTexte_RemplaceParAlias()
    {
        // Personne connue SANS monde (clé « Nom ») : un « @Monde » dans le texte
        // est un monde inconnu → remplacé en entier par l'alias.
        var sansMonde = new Speaker("Aria Volte", null);
        var r = Replacer(SceneWith(("Aria Volte", "Aria")), sansMonde);

        r.Apply("Aria Volte@Ragnarok salue.", Bram).Should().Be("Aria salue.");
        r.Apply("Aria Volte salue.", Bram).Should().Be("Aria salue.");
    }

    [Fact]
    public void NomAvecArobaseSansMondeDerriere_TraiteCommeNomSeul()
    {
        var r = Replacer(SceneWith(("Aria Volte@Ragnarok", "Aria")), Aria);

        r.Apply("Aria Volte@ salue.", Bram).Should().Be("Aria salue.");
    }

    [Fact]
    public void HomonymeLocuteurSansAlias_SonNomReste()
    {
        // Ne pas attribuer à l'un l'alias de l'autre : une action qu'il n'a pas faite.
        var ariaR = new Speaker("Aria Volte", "Ragnarok");
        var ariaL = new Speaker("Aria Volte", "Lich"); // sans alias
        var scene = SceneWith(("Aria Volte@Ragnarok", "Aria R"));
        var r = Replacer(scene, ariaR, ariaL);

        r.Apply("Aria Volte salue.", ariaL).Should().Be("Aria Volte salue.");
        // Mais l'autre homonyme, qui a un alias, reste protégé.
        r.Apply("Aria Volte salue.", ariaR).Should().Be("Aria R salue.");
    }
}
