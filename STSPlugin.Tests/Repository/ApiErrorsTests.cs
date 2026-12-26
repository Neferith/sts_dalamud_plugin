using FluentAssertions;
using STSPlugin.Repository;
using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace STSPlugin.Tests.Repository;

/// <summary>Tests des messages d'erreur de l'API.</summary>
public sealed class ApiErrorsTests
{
    /// <summary>Vérifie l'extraction du motif dans un objet JSON error.</summary>
    [Fact]
    public void GetMessage_ObjetError_ExtraitLeMotif()
    {
        var message = ApiErrors.GetMessage(
            HttpStatusCode.BadRequest, "{\"error\":\"Nom invalide\"}");

        message.Should().Be("Nom invalide");
    }

    /// <summary>Vérifie l'extraction du motif dans une chaîne JSON seule.</summary>
    [Fact]
    public void GetMessage_ChaineJson_ExtraitLeMotif()
    {
        var message = ApiErrors.GetMessage(
            HttpStatusCode.Conflict, "\"Limite atteinte : 1 fiche\"");

        message.Should().Be("Limite atteinte : 1 fiche");
    }

    /// <summary>Vérifie le message d'un corps vide pour une erreur 401.</summary>
    [Fact]
    public void GetMessage_CorpsVide401_MessageConnexionExpiree()
    {
        var message = ApiErrors.GetMessage(HttpStatusCode.Unauthorized, "");

        message.Should().Be("Connexion expirée. Reconnectez-vous dans les réglages.");
    }

    /// <summary>Vérifie le message d'un corps blanc pour une erreur 403.</summary>
    [Fact]
    public void GetMessage_CorpsVide403_MessageDroitInsuffisant()
    {
        var message = ApiErrors.GetMessage(HttpStatusCode.Forbidden, " ");

        message.Should().Be("Vous n'avez pas le droit de modifier cette fiche.");
    }

    /// <summary>Vérifie le message d'un corps vide pour une erreur 404.</summary>
    [Fact]
    public void GetMessage_CorpsVide404_MessageFicheIntrouvable()
    {
        var message = ApiErrors.GetMessage(HttpStatusCode.NotFound, "");

        message.Should().Be("Fiche introuvable sur le site.");
    }

    /// <summary>Vérifie le message d'un corps vide pour une autre erreur HTTP.</summary>
    [Fact]
    public void GetMessage_CorpsVide500_MessageCodeErreur()
    {
        var message = ApiErrors.GetMessage(HttpStatusCode.InternalServerError, "");

        message.Should().Be("Erreur du site (code 500).");
    }

    /// <summary>Une page HTML est traitée comme un corps vide.</summary>
    [Fact]
    public void GetMessage_PageHtml_TraiteCommeCorpsVide()
    {
        var message = ApiErrors.GetMessage(
            HttpStatusCode.BadGateway, "<html><body>502 Bad Gateway</body></html>");

        message.Should().Be("Erreur du site (code 502).");
    }

    /// <summary>Un objet JSON sans propriété error est traité comme un corps vide.</summary>
    [Fact]
    public void GetMessage_ObjetSansError_TraiteCommeCorpsVide()
    {
        var message = ApiErrors.GetMessage(
            HttpStatusCode.BadRequest, "{\"message\":\"Nom invalide\"}");

        message.Should().Be("Erreur du site (code 400).");
    }

    /// <summary>Une propriété error null est traitée comme un corps vide.</summary>
    [Fact]
    public void GetMessage_ErrorNull_TraiteCommeCorpsVide()
    {
        var message = ApiErrors.GetMessage(
            HttpStatusCode.BadRequest, "{\"error\":null}");

        message.Should().Be("Erreur du site (code 400).");
    }

    /// <summary>Une propriété error numérique est traitée comme un corps vide.</summary>
    [Fact]
    public void GetMessage_ErrorNumerique_TraiteCommeCorpsVide()
    {
        var message = ApiErrors.GetMessage(
            HttpStatusCode.BadRequest, "{\"error\":42}");

        message.Should().Be("Erreur du site (code 400).");
    }

    /// <summary>Vérifie les messages d'une connexion refusée.</summary>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "Nom ou mot de passe incorrect.")]
    [InlineData(HttpStatusCode.TooManyRequests, "Trop de tentatives. Réessayez dans une minute.")]
    [InlineData(HttpStatusCode.BadGateway, "Erreur du site (code 502).")]
    [InlineData(HttpStatusCode.NotFound, "Erreur du site (code 404).")]
    public void GetLoginMessage_SelonLeStatut(HttpStatusCode status, string expected)
        => ApiErrors.GetLoginMessage(status).Should().Be(expected);

    /// <summary>Vérifie qu'un appel raté ne montre jamais le détail technique.</summary>
    [Fact]
    public void GetFailureMessage_SelonLException()
    {
        ApiErrors.GetFailureMessage(new HttpRequestException("détail"))
            .Should().Be("Site injoignable. Réessayez dans un moment.");
        ApiErrors.GetFailureMessage(new TaskCanceledException("détail"))
            .Should().Be("Site injoignable. Réessayez dans un moment.");
        ApiErrors.GetFailureMessage(new JsonException("détail"))
            .Should().Be("Réponse du site illisible. Réessayez dans un moment.");
        ApiErrors.GetFailureMessage(new UriFormatException("détail"))
            .Should().Be("Adresse du site invalide.");
        ApiErrors.GetFailureMessage(new InvalidOperationException("détail"))
            .Should().Be("Adresse du site invalide.");
        ApiErrors.GetFailureMessage(new Exception("détail"))
            .Should().Be("Connexion impossible.");
    }
}
