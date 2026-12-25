using FluentAssertions;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>
/// Tests de la logique pure de la fenêtre d'export (lot 8.4) : premier bloc à copier,
/// début d'un bloc pour la liste (marques de mise en forme retirées, emoji à la coupe,
/// bloc vide), limite de l'aperçu (200/201 lignes), textes « 1 message » / « 6 messages ».
/// </summary>
public sealed class ExportWindowModelTests
{
    // ---------------------------------------------------------------- Premier bloc à copier

    [Fact]
    public void FirstUncopiedBlock_AucunBloc_Null()
    {
        ExportWindowModel.FirstUncopiedBlock(0, new HashSet<int>()).Should().BeNull();
    }

    [Fact]
    public void FirstUncopiedBlock_AucunCopie_PremierBloc()
    {
        ExportWindowModel.FirstUncopiedBlock(3, new HashSet<int>()).Should().Be(0);
    }

    [Fact]
    public void FirstUncopiedBlock_CertainsCopies_PremierNonCopie()
    {
        ExportWindowModel.FirstUncopiedBlock(4, new HashSet<int> { 0, 1 }).Should().Be(2);
        ExportWindowModel.FirstUncopiedBlock(4, new HashSet<int> { 0, 2 }).Should().Be(1);
    }

    [Fact]
    public void FirstUncopiedBlock_TousCopies_Null()
    {
        ExportWindowModel.FirstUncopiedBlock(2, new HashSet<int> { 0, 1 }).Should().BeNull();
    }

    // ---------------------------------------------------------------- Début d'un bloc (affichage seulement)

    [Fact]
    public void BlockPreview_MarquesDeMiseEnForme_Retirees()
    {
        ExportWindowModel.BlockPreview("**Gras**").Should().Be("Gras");
        ExportWindowModel.BlockPreview("_italique_").Should().Be("italique");
        ExportWindowModel.BlockPreview("> citation").Should().Be("citation");
        ExportWindowModel.BlockPreview("a " + (char)92 + " b").Should().Be("a b");
        ExportWindowModel.BlockPreview("zero" + (char)0x200B + "width").Should().Be("zerowidth");
    }

    [Fact]
    public void BlockPreview_EnTeteDeScene_DieseDeTeteRetire()
    {
        // Un bloc qui commence par l'en-tête Markdown de la scène.
        ExportWindowModel.BlockPreview("# Scène du 22/12\n\npremière ligne")
            .Should().Be("Scène du 22/12 première ligne");
    }

    [Fact]
    public void BlockPreview_LignesVides_RetoursALaLigneEnEspacesReduites()
    {
        ExportWindowModel.BlockPreview("ligne 1\n\n\nligne 2").Should().Be("ligne 1 ligne 2");
        ExportWindowModel.BlockPreview("ligne 1\r\nligne 2").Should().Be("ligne 1 ligne 2");
    }

    [Fact]
    public void BlockPreview_SingleLine_Inchangee()
    {
        ExportWindowModel.BlockPreview("une seule ligne").Should().Be("une seule ligne");
    }

    [Fact]
    public void BlockPreview_Court_InchangeSansEllipse()
    {
        ExportWindowModel.BlockPreview("Bonjour à tous.").Should().Be("Bonjour à tous.");
    }

    [Fact]
    public void BlockPreview_BlocVide_Vide()
    {
        ExportWindowModel.BlockPreview("").Should().Be("");
        ExportWindowModel.BlockPreview("**_>").Should().Be("");
    }

    [Fact]
    public void BlockPreview_Long_CoupeAvecEllipse()
    {
        var longText = new string('a', 100);
        var result = ExportWindowModel.BlockPreview(longText);
        result.Should().EndWith("…");
        result.Should().HaveLength(ExportWindowModel.MaxBlockPreviewChars + 1);
    }

    [Fact]
    public void BlockPreview_EmojiALaCoupe_PasDePaireCoupee()
    {
        // 47 « a » puis l'emoji 😀 (paire de substitution, 2 caractères) : une coupe
        // à 48 tomberait entre les deux moitiés — il faut reculer d'un caractère.
        var text = new string('a', 47) + "😀" + "xyz";
        var result = ExportWindowModel.BlockPreview(text);
        result.Should().EndWith("…");
        result[..^1].Should().NotContain("😀"); // l'emoji n'est pas coupé en deux
        result[..^1].Should().Be(new string('a', 47));

        // 46 « a » + emoji : la paire tient entièrement dans la coupe.
        var text2 = new string('a', 46) + "😀" + "xyz";
        var result2 = ExportWindowModel.BlockPreview(text2);
        result2.Should().Be(new string('a', 46) + "😀…");
    }

    // ---------------------------------------------------------------- Limite de l'aperçu

    [Fact]
    public void PreviewLines_200Lignes_PasTronque()
    {
        var text = string.Join('\n', Enumerable.Range(1, 200).Select(i => $"ligne {i}"));
        var (lines, truncated) = ExportWindowModel.PreviewLines(text);
        lines.Should().HaveCount(200);
        truncated.Should().BeFalse();
    }

    [Fact]
    public void PreviewLines_201Lignes_TronqueALaLimite()
    {
        var text = string.Join('\n', Enumerable.Range(1, 201).Select(i => $"ligne {i}"));
        var (lines, truncated) = ExportWindowModel.PreviewLines(text);
        lines.Should().HaveCount(200);
        lines[^1].Should().Be("ligne 200");
        truncated.Should().BeTrue();
    }

    // ---------------------------------------------------------------- Textes compteurs

    [Fact]
    public void BlocksToCopyLabel_UnMessage()
    {
        ExportWindowModel.BlocksToCopyLabel(1).Should().Be("1 message à coller dans l'ordre");
    }

    [Fact]
    public void BlocksToCopyLabel_SixMessages()
    {
        ExportWindowModel.BlocksToCopyLabel(6).Should().Be("6 messages à coller dans l'ordre");
    }

    [Fact]
    public void CopiedCountLabel_DeuxSurSix()
    {
        ExportWindowModel.CopiedCountLabel(2, 6).Should().Be("2 messages copiés sur 6");
        ExportWindowModel.CopiedCountLabel(1, 6).Should().Be("1 message copié sur 6");
    }
}
