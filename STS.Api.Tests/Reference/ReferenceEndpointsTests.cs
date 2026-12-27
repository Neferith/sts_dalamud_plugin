using System.Net;
using System.Net.Http.Json;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sts.Api.Auth;
using Sts.Api.Endpoints;
using Sts.Api.Services;
using Sts.Domain.DataSource;
using Sts.Infrastructure.Data;
using Xunit;

namespace Sts.Api.Tests.Reference;

/// <summary>Appelle les vraies routes, avec une vraie base. Les droits sont testés dans EndpointAuthorizationTests.</summary>
public sealed class ReferenceEndpointsTests : IAsyncLifetime
{
    private const string LegacyData = "{ \"jobs\" : [ ],\r\n \"ancien\": \"é \\u00E9\" }";

    private readonly TemporaryDatabase _database = new();
    private readonly string _legacyFile = Path.GetTempFileName();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await File.WriteAllTextAsync(_legacyFile, LegacyData);
        _database.Migrate();

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["Sts:DataFilePath"] = _legacyFile;
        builder.Services.AddDbContext<StsDbContext>(options => options.UseSqlite(_database.ConnectionString));
        builder.Services.AddSingleton<DataService>();
        builder.Services.AddReferenceData();
        // Droits neutralisés : ces tests portent sur le contenu des réponses.
        builder.Services.AddAuthorization(options =>
            options.AddPolicy(AuthorizationPolicies.Admin, policy => policy.RequireAssertion(_ => true)));

        _app = builder.Build();
        _app.UseAuthorization();
        _app.MapDataEndpoints();
        _app.MapReferenceEndpoints();
        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.First()) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        _database.Dispose();
        File.Delete(_legacyFile);
    }

    /// <summary>Avant le premier import, le plugin doit garder sa dernière copie : pas de données vides.</summary>
    [Fact]
    public async Task DonneesV2_BaseVide_Repond503()
        => (await _client.GetAsync("/api/v2/data")).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

    /// <summary>L'adresse rend exactement le contenu de reference.json : le script de mise à jour s'en sert.</summary>
    [Fact]
    public async Task DonneesV2_BaseRemplie_RendLeFichierLivre()
    {
        await _database.FillAsync();

        var response = await _client.GetAsync("/api/v2/data");

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        (await response.Content.ReadAsStringAsync()).Should().Be(TemporaryDatabase.ReferenceText);
    }

    /// <summary>La 25.5 reçoit toujours son fichier, à l'octet près, même après une modification dans l'admin.</summary>
    [Fact]
    public async Task AnciennesDonnees_JamaisModifiees()
    {
        await _database.FillAsync();

        await _client.PostAsJsonAsync("/api/jobs", new { id = "nouveau", name = "Nouveau" });

        (await _client.GetByteArrayAsync("/api/data")).Should().Equal(Encoding.UTF8.GetBytes(LegacyData));
        (await File.ReadAllTextAsync(_legacyFile)).Should().Be(LegacyData);
    }

    /// <summary>Créer, lire, modifier puis supprimer, pour chaque sorte d'élément.</summary>
    [Theory]
    [InlineData("characteristics", """{ "id": "essai", "name": "NOM", "values": [{ "id": "a", "name": "A" }] }""")]
    [InlineData("action-types", """{ "id": "essai", "name": "NOM", "characteristics": [{ "id": "type_attaque" }] }""")]
    [InlineData("actions", """{ "id": "essai", "name": "NOM", "details": { "type": "attaque" } }""")]
    [InlineData("traits", """{ "id": "essai", "name": "NOM", "category": "Job", "effects": [{ "type": "Manual" }] }""")]
    [InlineData("jobs", """{ "id": "essai", "name": "NOM" }""")]
    [InlineData("abilities", """{ "id": "essai", "name": "NOM", "category": "Job", "levels": [{ "level": 1, "description": "" }] }""")]
    public async Task ChaqueSorte_CycleComplet(string route, string body)
    {
        await _database.FillAsync();

        var created = await SendAsync(HttpMethod.Post, $"/api/{route}", body.Replace("NOM", "Avant"));
        var twice = await SendAsync(HttpMethod.Post, $"/api/{route}", body.Replace("NOM", "Avant"));
        var updated = await SendAsync(HttpMethod.Put, $"/api/{route}/essai", body.Replace("NOM", "Après"));
        var read = await _client.GetFromJsonAsync<JobData>($"/api/{route}/essai");
        var all = await _client.GetFromJsonAsync<List<JobData>>($"/api/{route}");
        var deleted = await _client.DeleteAsync($"/api/{route}/essai");
        var missing = await _client.GetAsync($"/api/{route}/essai");

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        twice.StatusCode.Should().Be(HttpStatusCode.Conflict);
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        read!.Name.Should().Be("Après");
        all!.Last().Name.Should().Be("Après");
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Put, $"/api/{route}/essai", body)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _client.DeleteAsync($"/api/{route}/essai")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>Le motif du refus est lisible tel quel par l'admin.</summary>
    [Fact]
    public async Task Creation_Incoherente_Rend400AvecLeMotif()
    {
        await _database.FillAsync();

        var response = await SendAsync(HttpMethod.Post, "/api/actions",
            """{ "id": "ombre", "name": "Se cacher", "details": { "type": "discretion", "values": { "type_attaque": "melee" } } }""");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync())
            .Should().Be("action « Se cacher » : « Discrétion » n'a pas de caractéristique « Type d'attaque »");
    }

    /// <summary>Un champ inconnu serait perdu en silence, comme l'arme principale des jobs dans la 25.5.</summary>
    [Fact]
    public async Task Modification_ChampInconnu_Rend400()
    {
        await _database.FillAsync();

        var response = await SendAsync(HttpMethod.Put, "/api/jobs/barde", """{ "name": "Barde", "arme": "arc" }""");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("arme");
    }

    /// <summary>Supprimer un élément utilisé est refusé, avec ce qui l'utilise.</summary>
    [Fact]
    public async Task Suppression_ElementUtilise_Rend409()
    {
        await _database.FillAsync();

        var response = await _client.DeleteAsync("/api/jobs/moine");

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().StartWith("Suppression impossible, encore utilisé :")
            .And.Contain("trait « Volee de coups »");
        _database.Load().Jobs.Should().Contain(job => job.Id == "moine");
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string json)
        => _client.SendAsync(new HttpRequestMessage(method, url)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });
}
