namespace Sts.Api.Endpoints;

/// <summary>Liste des routes de l'API.</summary>
public static class StsEndpoints
{
    /// <summary>Enregistre toutes les routes. Une nouvelle famille s'ajoute ici, pour que ses droits soient testés.</summary>
    /// <param name="app">Application à compléter.</param>
    public static void MapStsEndpoints(this WebApplication app)
    {
        app.MapUserEndpoints();             // CRUD /api/users          (admin)
        app.MapCharacterEndpoints();        // CRUD /api/characters     (connecté, puis propriétaire ou admin)
        app.MapAuthEndpoints(app.Configuration); // POST /api/auth/login (public)
        app.MapDataEndpoints();             // GET  /api/data           (public — plugin)
        app.MapRulesEndpoints();            // GET  /api/rules          (public — web) + écriture (admin)
        app.MapJobEndpoints();              // CRUD /api/jobs           (admin) + export PDF (connecté)
        app.MapTraitEndpoints();            // CRUD /api/traits         (admin)
        app.MapAbilityEndpoints();          // CRUD /api/abilities      (admin)
        app.MapActionEndpoints();           // CRUD /api/actions        (admin)
        app.MapImageEndpoints();            // CRUD /api/images         (admin)
        app.MapQuickLinksEndpoints();       // GET  /api/quick-links    (public) + CRUD (admin)
        app.MapSiteSettingsEndpoints();     // GET  /api/site-settings  (public) + PUT (admin)
        app.MapHomeCardEndpoints();         // GET  /api/home-cards     (public) + CRUD (admin)
        app.MapDiscordMappingsEndpoints();  // /api/discord             (admin) ← supprimer si Discord désactivé
    }
}
