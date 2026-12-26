using FluentAssertions;
using Sts.Domain.Character;
using STSPlugin.Auth;
using STSPlugin.Repository;
using STSPlugin.UseCases.Auth;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace STSPlugin.Tests.Repository;

/// <summary>Tests des écritures HTTP du repository distant des personnages.</summary>
public sealed class RemoteCharacterRepositoryTests
{
    /// <summary>Vérifie qu'une sauvegarde sans jeton échoue sans appel HTTP.</summary>
    [Fact]
    public async Task SaveAsync_SansJeton_ErreurClaireSansAppel()
    {
        var handler = new FakeHttpMessageHandler();
        var repository = CreateRepository(handler, null);

        var act = () => repository.SaveAsync(NewCharacter());

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Non connecté à l'API.");
        handler.Requests.Should().BeEmpty();
    }

    /// <summary>Vérifie qu'une suppression sans jeton échoue sans appel HTTP.</summary>
    [Fact]
    public async Task DeleteAsync_SansJeton_ErreurClaireSansAppel()
    {
        var handler = new FakeHttpMessageHandler();
        var repository = CreateRepository(handler, null);

        var act = () => repository.DeleteAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Non connecté à l'API.");
        handler.Requests.Should().BeEmpty();
    }

    /// <summary>Vérifie qu'un PUT refusé lève le motif renvoyé par l'API.</summary>
    [Fact]
    public async Task SaveAsync_PutErreur_ExceptionLisible()
    {
        var handler = new FakeHttpMessageHandler();
        var character = NewCharacter();
        handler.Enqueue(HttpStatusCode.OK, JsonSerializer.Serialize(character, JsonSerializerOptions.Web));
        handler.Enqueue(HttpStatusCode.BadRequest, "{\"error\":\"Nom invalide\"}");
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.SaveAsync(character);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Nom invalide");
    }

    /// <summary>Vérifie qu'un DELETE 404 lève le message fiche introuvable.</summary>
    [Fact]
    public async Task DeleteAsync_Erreur404_MessageFicheIntrouvable()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(HttpStatusCode.NotFound);
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.DeleteAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Fiche introuvable sur le site.");
    }

    /// <summary>Vérifie qu'un POST refusé utilise aussi l'extraction JSON commune.</summary>
    [Fact]
    public async Task SaveAsync_PostErreurObjet_ExtraitLeMotif()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(HttpStatusCode.NotFound);
        handler.Enqueue(HttpStatusCode.BadRequest, "{\"error\":\"Création invalide\"}");
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.SaveAsync(NewCharacter());

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Création invalide");
    }

    /// <summary>Vérifie qu'un GET préliminaire 401 produit une erreur lisible.</summary>
    [Fact]
    public async Task SaveAsync_GetPreliminaire401_MessageConnexionExpiree()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(HttpStatusCode.Unauthorized);
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.SaveAsync(NewCharacter());

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Connexion expirée. Reconnectez-vous dans les réglages.");
        handler.Requests.Should().HaveCount(1);
    }

    /// <summary>Vérifie qu'un PUT réussi pose le jeton sur chaque requête.</summary>
    [Fact]
    public async Task SaveAsync_PutSucces_PoseJetonSurChaqueRequete()
    {
        var handler = new FakeHttpMessageHandler();
        var character = NewCharacter();
        handler.Enqueue(HttpStatusCode.OK, JsonSerializer.Serialize(character, JsonSerializerOptions.Web));
        handler.Enqueue(HttpStatusCode.NoContent);
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.SaveAsync(character);

        await act.Should().NotThrowAsync();
        handler.Requests.Select(r => r.Method).Should().Equal(HttpMethod.Get, HttpMethod.Put);
        handler.Requests.Should().OnlyContain(r => r.Token == "jwt");
        handler.Requests[1].Uri.Should().Be(
            new Uri($"https://api.test/api/characters/{character.Id}"));
    }

    /// <summary>Vérifie qu'une création POST réussie termine sans erreur.</summary>
    [Fact]
    public async Task SaveAsync_PostSucces_NeLeverPasException()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(HttpStatusCode.NotFound);
        handler.Enqueue(HttpStatusCode.NoContent);
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.SaveAsync(NewCharacter());

        await act.Should().NotThrowAsync();
        handler.Requests.Select(r => r.Method).Should().Equal(HttpMethod.Get, HttpMethod.Post);
        handler.Requests.Should().OnlyContain(r => r.Token == "jwt");
    }

    /// <summary>Vérifie qu'un DELETE réussi termine sans erreur et avec le jeton.</summary>
    [Fact]
    public async Task DeleteAsync_Succes_NeLeverPasException()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(HttpStatusCode.NoContent);
        var repository = CreateRepository(handler, "jwt");
        var id = Guid.NewGuid();

        var act = () => repository.DeleteAsync(id);

        await act.Should().NotThrowAsync();
        handler.Requests.Should().ContainSingle();
        handler.Requests[0].Method.Should().Be(HttpMethod.Delete);
        handler.Requests[0].Token.Should().Be("jwt");
        handler.Requests[0].Uri.Should().Be(new Uri($"https://api.test/api/characters/{id}"));
    }

    /// <summary>Vérifie les messages d'un PUT à corps vide pour chaque statut.</summary>
    [Theory]
    [InlineData(401, "Connexion expirée. Reconnectez-vous dans les réglages.")]
    [InlineData(403, "Vous n'avez pas le droit de modifier cette fiche.")]
    [InlineData(404, "Fiche introuvable sur le site.")]
    [InlineData(500, "Erreur du site (code 500).")]
    public async Task SaveAsync_PutCorpsVide_MessageSelonStatut(int statusCode, string expected)
    {
        var handler = new FakeHttpMessageHandler();
        var character = NewCharacter();
        handler.Enqueue(HttpStatusCode.OK, JsonSerializer.Serialize(character, JsonSerializerOptions.Web));
        handler.Enqueue((HttpStatusCode)statusCode);
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.SaveAsync(character);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage(expected);
    }

    /// <summary>Vérifie le 409 de création renvoyé sous forme de chaîne JSON.</summary>
    [Fact]
    public async Task SaveAsync_PostConflictChaineJson_ExtraitLeMotif()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(HttpStatusCode.NotFound);
        handler.Enqueue(HttpStatusCode.Conflict, "\"Limite atteinte : 1 fiche\"");
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.SaveAsync(NewCharacter());

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Limite atteinte : 1 fiche");
    }

    /// <summary>Vérifie qu'un jeton vide est traité comme une absence de connexion.</summary>
    [Fact]
    public async Task SaveAsync_JetonVide_ErreurClaireSansAppel()
    {
        var handler = new FakeHttpMessageHandler();
        var repository = CreateRepository(handler, "");

        var act = () => repository.SaveAsync(NewCharacter());

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Non connecté à l'API.");
        handler.Requests.Should().BeEmpty();
    }

    /// <summary>Vérifie qu'une suppression avec jeton vide n'appelle pas l'API.</summary>
    [Fact]
    public async Task DeleteAsync_JetonVide_ErreurClaireSansAppel()
    {
        var handler = new FakeHttpMessageHandler();
        var repository = CreateRepository(handler, "");

        var act = () => repository.DeleteAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Non connecté à l'API.");
        handler.Requests.Should().BeEmpty();
    }

    /// <summary>Un site injoignable produit le message réseau prévu par le plan.</summary>
    [Fact]
    public async Task SaveAsync_SiteInjoignable_MessageDuPlan()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(new HttpRequestException("offline"));
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.SaveAsync(NewCharacter());

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Site injoignable. Réessayez dans un moment.");
    }

    /// <summary>Un délai dépassé produit le même message réseau que le plan.</summary>
    [Fact]
    public async Task DeleteAsync_DepassementDelai_MessageDuPlan()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(new TaskCanceledException("timeout"));
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.DeleteAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Site injoignable. Réessayez dans un moment.");
    }

    /// <summary>Vérifie qu'une liste refusée produit une erreur lisible.</summary>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "", "Connexion expirée. Reconnectez-vous dans les réglages.")]
    [InlineData(HttpStatusCode.BadGateway, "<html>502</html>", "Erreur du site (code 502).")]
    public async Task GetAllAsync_Refus_MessageLisible(HttpStatusCode status, string body, string expected)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(status, body);
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.GetAllAsync();

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage(expected);
    }

    /// <summary>Vérifie qu'une réponse illisible n'affiche pas d'erreur technique.</summary>
    [Fact]
    public async Task GetAllAsync_ReponseIllisible_MessageLisible()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Enqueue(HttpStatusCode.OK, "<html>maintenance</html>");
        var repository = CreateRepository(handler, "jwt");

        var act = () => repository.GetAllAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Réponse du site illisible. Réessayez dans un moment.");
    }

    private static RemoteCharacterRepository CreateRepository(
        FakeHttpMessageHandler handler, string? token) => new(
        "https://api.test", new FakeGetTokenUseCase(token), new AuthState(), new HttpClient(handler));

    private static Character NewCharacter() => new()
    {
        Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        Name = "Alisa",
    };

    private sealed class FakeGetTokenUseCase(string? token) : IGetTokenUseCase
    {
        public Task<string?> ExecuteAsync() => Task.FromResult(token);
    }

    private sealed record RecordedRequest(
        HttpMethod Method, Uri? Uri, string? Token, string? Body);

    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<object> _responses = new();

        public List<RecordedRequest> Requests { get; } = [];

        public void Enqueue(HttpStatusCode statusCode, string body = "")
            => _responses.Enqueue(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(body),
            });

        public void Enqueue(Exception exception) => _responses.Enqueue(exception);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedRequest(
                request.Method,
                request.RequestUri,
                request.Headers.Authorization?.Parameter,
                body));

            if (_responses.Count == 0)
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(""),
                };

            var response = _responses.Dequeue();
            if (response is Exception exception)
                throw exception;
            return (HttpResponseMessage)response;
        }
    }
}
