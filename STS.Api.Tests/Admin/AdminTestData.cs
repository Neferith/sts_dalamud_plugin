using System.Net;
using System.Text;
using Sts.Admin.Models;
using Sts.Admin.Services;
using Sts.Domain.Content.Models;
using Sts.Domain.DataSource;

namespace Sts.Api.Tests.Admin;

/// <summary>Données de l'admin pour les tests.</summary>
internal static class AdminTestData
{
    internal const string Characteristics = """
        [{ "id": "distance", "name": "Distance", "values": [{ "id": "contact", "name": "Contact" }, { "id": "a_distance", "name": "À distance" }] },
         { "id": "degats", "name": "Dégâts", "values": [{ "id": "physique", "name": "Physique" }, { "id": "magique", "name": "Magique" }] },
         { "id": "sujet", "name": "Sujet", "values": [{ "id": "vie", "name": "Vie" }] }]
        """;

    internal const string ActionTypes = """
        [{ "id": "attaque", "name": "Attaque", "requirements": ["Weapon"], "characteristics": [{ "id": "degats", "defaultValue": "physique" }, { "id": "distance" }] },
         { "id": "defense", "name": "Défense", "characteristics": [{ "id": "distance" }], "requirements": [] },
         { "id": "discretion", "name": "Discrétion", "characteristics": [], "requirements": [] }]
        """;

    internal const string Actions = """
        [{ "id": "melee", "name": "Attaque mêlée", "contexts": ["attaque_melee"], "requirements": ["Weapon"],
           "details": { "type": "attaque", "values": { "distance": "contact" } } },
         { "id": "ancienne", "name": "Ancienne", "contexts": ["discretion"], "requirements": [] }]
        """;

    internal const string Traits = """
        [{ "id": "noble", "name": "Noble", "category": "Origine" },
         { "id": "savoir_histoire", "name": "Histoire", "category": "Connaissance" },
         { "id": "savoir_poisons", "name": "Poisons", "category": "Connaissance" },
         { "id": "pistolero", "name": "Pistolero", "category": "Job" }]
        """;

    internal const string Abilities = """
        [{ "id": "arc", "name": "Arc", "category": "Weapon" }, { "id": "ruee", "name": "Ruée", "category": "RoleDps" }]
        """;

    /// <summary>Types et caractéristiques.</summary>
    internal static RollDefinitions Definitions => new(
        ReferenceJson.Parse<List<ActionTypeData>>(ActionTypes),
        ReferenceJson.Parse<List<CharacteristicData>>(Characteristics));
}

/// <summary>API simulée : rend des listes fixes, retient ce que l'admin envoie.</summary>
internal sealed class FakeApi : HttpMessageHandler
{
    /// <summary>Demandes d'écriture reçues : méthode et adresse, puis contenu.</summary>
    internal List<(string Request, string Body)> Writes { get; } = [];

    /// <summary>Motif d'un refus. Null pour tout accepter.</summary>
    internal string? Refusal { get; set; }

    /// <summary>Client branché sur cette API.</summary>
    internal ApiClient Client
        => new(new HttpClient(this) { BaseAddress = new Uri("http://admin.test/") }, new AuthService(null!), null!);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        var url = request.RequestUri!.AbsolutePath;
        if (request.Method == HttpMethod.Get)
            return Answer(HttpStatusCode.OK, url switch
            {
                "/api/characteristics" => AdminTestData.Characteristics,
                "/api/action-types" => AdminTestData.ActionTypes,
                "/api/actions" => AdminTestData.Actions,
                "/api/jobs" => """[{ "id": "barde", "name": "Barde", "primaryWeaponId": "arc" }]""",
                "/api/traits" => AdminTestData.Traits,
                "/api/abilities" => AdminTestData.Abilities,
                "/api/characters" or "/api/users" => "[]",
                _ => throw new InvalidOperationException(url),
            });

        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(token);
        Writes.Add(($"{request.Method} {url}", body));
        return Refusal is not null
            ? Answer(HttpStatusCode.BadRequest, Refusal)
            : Answer(HttpStatusCode.OK, body);
    }

    private static HttpResponseMessage Answer(HttpStatusCode status, string body)
        => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
