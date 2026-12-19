using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using System;
using System.Text;

namespace Sts.Api.Utils;

/// <summary>
/// Validateur de secrets de configuration.
/// Refuse de démarrer en production si une valeur est absente, placeholder, ou trop courte.
/// Les messages d'erreur ne contiennent jamais la valeur du secret, seulement sa clé.
/// </summary>
public static class SecretValidator
{
    /// <summary>
    /// Valide une valeur de secret.
    /// </summary>
    /// <param name="value">La valeur à valider (peut être null).</param>
    /// <param name="keyName">Nom de la clé de configuration (ex: "Jwt:Secret").</param>
    /// <param name="isDevelopment">True si l'environnement est Development.</param>
    /// <param name="minLength">Longueur minimale requise (en octets UTF-8).</param>
    /// <returns>La valeur validée.</returns>
    /// <exception cref="InvalidOperationException">Si la valeur est invalide.</exception>
    public static string Validate(string? value, string keyName, bool isDevelopment, int minLength)
    {
        // La présence est toujours requise, quel que soit l'environnement.
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"{keyName} est absent ou vide. Définir la variable d'environnement correspondante.");

        // En Development, on assouplit seulement le placeholder et la longueur.
        if (isDevelopment)
            return value;

        if (value.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"{keyName} contient une valeur par défaut. Remplacer par un vrai secret.");

        var byteCount = Encoding.UTF8.GetByteCount(value);
        if (byteCount < minLength)
            throw new InvalidOperationException($"{keyName} est trop court ({byteCount} octets, minimum {minLength}).");

        return value;
    }

    /// <summary>
    /// Lit et valide une valeur de secret depuis la configuration.
    /// </summary>
    /// <param name="config">Configuration.</param>
    /// <param name="key">Clé de configuration (ex: "Jwt:Secret").</param>
    /// <param name="env">Environnement hôte.</param>
    /// <param name="minLength">Longueur minimale en octets UTF-8 (défaut : 32).</param>
    /// <returns>La valeur validée.</returns>
    public static string RequireSecret(IConfiguration config, string key, IHostEnvironment env, int minLength = 32)
    {
        var value = config[key];
        return Validate(value, key, env.IsDevelopment(), minLength);
    }
}
