using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sts.Api.Auth;
using Sts.Api.Endpoints;
using Sts.Api.Services;
using Sts.Domain.Character;
using Sts.Domain.Content.UseCases;
using Sts.Domain.User;
using STS.Export;
using Xunit;

namespace Sts.Api.Tests.Api;

/// <summary>Vérifie qui a le droit d'appeler chaque route de l'API.</summary>
public class EndpointAuthorizationTests
{
    private const string Public = "public";
    private const string Connecte = "connecté";
    private const string Admin = "admin";
    private const string Personne = "personne";

    /// <summary>
    /// Seules routes ouvertes à d'autres que les administrateurs. N'en ajouter une que si le site
    /// ou le plugin en a besoin pour un joueur.
    /// </summary>
    private static readonly Dictionary<string, string> OpenRoutes = new()
    {
        ["GET /api/data"] = Public,
        ["GET /api/v2/data"] = Public,
        ["GET /api/rules"] = Public,
        ["GET /api/quick-links"] = Public,
        ["GET /api/site-settings"] = Public,
        ["GET /api/home-cards"] = Public,
        ["POST /api/auth/login"] = Public,
        ["GET /api/characters/{id:guid}/image"] = Public,

        // Le propriétaire ou un admin seulement : contrôlé dans la route par CharacterAccess.
        ["GET /api/characters"] = Connecte,
        ["POST /api/characters"] = Connecte,
        ["GET /api/characters/{id:guid}"] = Connecte,
        ["PUT /api/characters/{id:guid}"] = Connecte,
        ["DELETE /api/characters/{id:guid}"] = Connecte,
        ["POST /api/characters/{id:guid}/image"] = Connecte,
        ["GET /api/characters/{id:guid}/export/discord"] = Connecte,
        ["GET /api/characters/{id:guid}/export/pdf"] = Connecte,
        ["GET /api/characters/{id:guid}/export/fiche"] = Connecte,

        // Fiche vierge d'un job, proposée aux membres sur le site.
        ["GET /api/jobs/{id}/export/pdf"] = Connecte,
    };

    [Fact]
    public async Task Toute_route_absente_de_la_liste_est_reservee_aux_admins()
    {
        var routes = await ReadAccessAsync();

        var wrong = routes
            .Where(route => !OpenRoutes.ContainsKey(route.Key) && route.Value != Admin)
            .Select(route => $"{route.Key} : {route.Value}");

        // Une seule chaîne, pour que l'échec cite toutes les routes fautives.
        string.Join(Environment.NewLine, wrong).Should().BeEmpty();
    }

    [Fact]
    public async Task Les_routes_ouvertes_gardent_le_droit_prevu()
    {
        var routes = await ReadAccessAsync();

        routes.Where(route => OpenRoutes.ContainsKey(route.Key)).Should().BeEquivalentTo(OpenRoutes);
    }

    private static async Task<Dictionary<string, string>> ReadAccessAsync()
    {
        await using var app = BuildApp();
        var routes = new Dictionary<string, string>();
        foreach (var endpoint in ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints))
        {
            var route = (RouteEndpoint)endpoint;
            var access = await ReadAccessAsync(app.Services, route);
            foreach (var method in route.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods)
                routes.Add($"{method} {route.RoutePattern.RawText!.TrimEnd('/')}", access);
        }

        return routes;
    }

    private static async Task<string> ReadAccessAsync(IServiceProvider services, RouteEndpoint route)
    {
        if (await IsAllowedAsync(services, route, new ClaimsPrincipal(new ClaimsIdentity()))) return Public;
        if (await IsAllowedAsync(services, route, UserWithRole("member"))) return Connecte;
        return await IsAllowedAsync(services, route, UserWithRole("admin")) ? Admin : Personne;
    }

    /// <summary>Applique la même décision que le middleware d'autorisation.</summary>
    private static async Task<bool> IsAllowedAsync(
        IServiceProvider services, RouteEndpoint route, ClaimsPrincipal user)
    {
        if (route.Metadata.GetMetadata<IAllowAnonymous>() is not null) return true;

        var policy = await AuthorizationPolicy.CombineAsync(
            services.GetRequiredService<IAuthorizationPolicyProvider>(),
            route.Metadata.GetOrderedMetadata<IAuthorizeData>(),
            route.Metadata.GetOrderedMetadata<AuthorizationPolicy>());
        if (policy is null) return true;

        var result = await services.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(user, resource: null, policy);
        return result.Succeeded;
    }

    private static ClaimsPrincipal UserWithRole(string role)
        => new(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], authenticationType: "test"));

    /// <summary>Enregistre les vraies routes. Les services sont seulement déclarés : aucune route n'est appelée.</summary>
    private static WebApplication BuildApp()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthorization(options => options.AddStsPolicies());

        Type[] knownTypes =
        [
            typeof(IGetRulesUseCase), typeof(ICharacterRepository), typeof(IUserRepository),
            typeof(IExportJobSheetPdfUseCase),
        ];
        var services = knownTypes
            .SelectMany(type => type.Assembly.GetExportedTypes())
            .Where(type => type is { IsInterface: true, IsGenericTypeDefinition: false })
            .Append(typeof(DataService));
        foreach (var service in services)
            builder.Services.AddSingleton(service, _ => throw new InvalidOperationException("Service non disponible en test."));

        builder.Services.AddReferenceData();

        var app = builder.Build();
        app.MapStsEndpoints();
        return app;
    }
}
