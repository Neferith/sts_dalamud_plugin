using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Sts.Api.Utils;
using Sts.Domain.User;

namespace Sts.Api.Services;

/// <summary>
/// Service hébergé exécuté au démarrage de l'API.
/// Lit les identifiants admin depuis la configuration et crée le compte
/// s'il n'existe pas encore en base.
///
/// En production, si l'admin n'existe pas et que le mot de passe configuré
/// est absent, placeholder ou trop court, l'API refuse de démarrer.
///
/// Configuration attendue dans <c>appsettings.json</c> / variables d'environnement :
/// <code>
/// "Admin": {
///   "Username": "...",
///   "Password": "..."
/// }
/// </code>
/// </summary>
public class AdminSeedService : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration       _configuration;
    private readonly IHostEnvironment     _environment;
    private readonly ILogger<AdminSeedService> _logger;

    public AdminSeedService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger<AdminSeedService> logger)
    {
        _scopeFactory  = scopeFactory;
        _configuration = configuration;
        _environment   = environment;
        _logger        = logger;
    }

    /// <inheritdoc/>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var username = _configuration["Admin:Username"];
        var password = _configuration["Admin:Password"];

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            if (!_environment.IsDevelopment())
                throw new InvalidOperationException("Admin:Username ou Admin:Password est absent de la configuration.");

            _logger.LogWarning("AdminSeedService: Admin:Username ou Admin:Password absent. Aucun compte admin ne sera créé.");
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        // Si l'admin existe déjà, la valeur configurée du mot de passe est inutilisée :
        // on ne la valide pas (elle pourrait être un placeholder sans conséquence).
        var existing = await userRepository.GetByUsernameAsync(username);
        if (existing is not null)
        {
            _logger.LogInformation("AdminSeedService: admin '{Username}' existe déjà, pas de seed.", username);
            return;
        }

        // L'admin n'existe pas : le mot de passe doit être valide pour créer le compte.
        password = SecretValidator.Validate(password, "Admin:Password", _environment.IsDevelopment(), minLength: 12);

        var seedAdmin = scope.ServiceProvider.GetRequiredService<ISeedAdminUseCase>();
        await seedAdmin.ExecuteAsync(username, password);
        _logger.LogInformation("AdminSeedService: seed admin terminé pour '{Username}'.", username);
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
