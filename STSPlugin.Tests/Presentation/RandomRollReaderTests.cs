using FluentAssertions;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests de lecture des messages /random.</summary>
public sealed class RandomRollReaderTests
{
    /// <summary>Vérifie que le /random du joueur local est accepté.</summary>
    [Fact]
    public void TryRead_PropreRandom_AccepteLaValeur()
    {
        var result = RandomRollReader.TryRead(true, true, "Jet : 123.", out var value);

        result.Should().BeTrue();
        value.Should().Be(123);
    }

    /// <summary>Le dé attendu se lit dans la vraie phrase du jeu, même si le résultat vaut le nombre de faces.</summary>
    [Theory]
    [InlineData("Lancer d'un dé 3 ! Vous obtenez un 1 !", 1)]
    [InlineData("Lancer d'un dé 3 ! Vous obtenez un 3 !", 3)]
    [InlineData("Vous obtenez un 2 sur 3.", 2)]
    public void TryRead_DeAttendu_LitLeResultat(string text, int expected)
    {
        RandomRollReader.TryRead(true, true, text, out var value, faces: 3).Should().BeTrue();
        value.Should().Be(expected);
    }

    /// <summary>Un /random d'une autre sorte n'est jamais pris pour celui qu'on attend.</summary>
    [Theory]
    [InlineData("Lancer d'un dé 3 ! Vous obtenez un 2 !", null)]
    [InlineData("Lancer d'un dé ! Vous obtenez un 2 !", 3)]
    [InlineData("Lancer d'un dé 6 ! Vous obtenez un 2 !", 3)]
    [InlineData("Lancer d'un dé 100 ! Vous obtenez un 3 !", 3)]
    public void TryRead_AutreSorteDeDe_Refuse(string text, int? faces)
        => RandomRollReader.TryRead(true, true, text, out _, faces).Should().BeFalse();

    /// <summary>Vérifie qu'une valeur supérieure à 999 est refusée.</summary>
    [Fact]
    public void TryRead_Valeur1000_Refusee()
    {
        var result = RandomRollReader.TryRead(true, true, "1000", out var value);

        result.Should().BeFalse();
        value.Should().Be(0);
    }

    /// <summary>Vérifie que le /random d'un autre joueur est refusé.</summary>
    [Fact]
    public void TryRead_AutreJoueur_Refuse()
    {
        var result = RandomRollReader.TryRead(true, false, "123", out var value);

        result.Should().BeFalse();
        value.Should().Be(0);
    }

    /// <summary>Vérifie qu'un message qui n'est pas un /random est refusé.</summary>
    [Fact]
    public void TryRead_AutreTypeMessage_Refuse()
    {
        var result = RandomRollReader.TryRead(false, true, "123", out var value);

        result.Should().BeFalse();
        value.Should().Be(0);
    }

    /// <summary>Vérifie qu'un texte sans nombre est refusé.</summary>
    [Fact]
    public void TryRead_TexteSansNombre_Refuse()
    {
        var result = RandomRollReader.TryRead(true, true, "Jet sans valeur", out var value);

        result.Should().BeFalse();
        value.Should().Be(0);
    }

    /// <summary>Vérifie que la valeur zéro est acceptée.</summary>
    [Fact]
    public void TryRead_ValeurZero_Acceptee()
    {
        var result = RandomRollReader.TryRead(true, true, "0", out var value);

        result.Should().BeTrue();
        value.Should().Be(0);
    }

    /// <summary>Vérifie que la valeur 999 est acceptée.</summary>
    [Fact]
    public void TryRead_Valeur999_Acceptee()
    {
        var result = RandomRollReader.TryRead(true, true, "999", out var value);

        result.Should().BeTrue();
        value.Should().Be(999);
    }
}
