using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace STSPlugin.Repository;

/// <summary>Construit les messages d'erreur renvoyés par l'API.</summary>
internal static class ApiErrors
{
    /// <summary>Message d'un site qui ne répond pas.</summary>
    internal const string SiteUnavailable = "Site injoignable. Réessayez dans un moment.";

    /// <summary>Message d'une réponse impossible à lire.</summary>
    internal const string UnreadableResponse = "Réponse du site illisible. Réessayez dans un moment.";

    /// <summary>Construit le message lisible associé à une réponse d'erreur.</summary>
    /// <param name="statusCode">Statut HTTP de la réponse.</param>
    /// <param name="body">Corps de la réponse.</param>
    /// <returns>Message à afficher ou à placer dans l'exception.</returns>
    internal static string GetMessage(HttpStatusCode statusCode, string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return GetEmptyBodyMessage(statusCode);

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.String)
                return doc.RootElement.GetString() ?? GetEmptyBodyMessage(statusCode);

            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("error", out var errorProp)
                && errorProp.ValueKind == JsonValueKind.String)
                return errorProp.GetString() ?? GetEmptyBodyMessage(statusCode);
        }
        catch (JsonException)
        {
            // Corps non JSON : utiliser le message associé au statut.
        }

        return GetEmptyBodyMessage(statusCode);
    }

    /// <summary>Construit le message d'une connexion refusée par le site.</summary>
    /// <param name="statusCode">Statut HTTP de la réponse.</param>
    /// <returns>Message à afficher.</returns>
    internal static string GetLoginMessage(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized => "Nom ou mot de passe incorrect.",
        HttpStatusCode.TooManyRequests => "Trop de tentatives. Réessayez dans une minute.",
        _ => $"Erreur du site (code {(int)statusCode}).",
    };

    /// <summary>Construit le message d'un appel au site qui n'a pas abouti.</summary>
    /// <param name="exception">Exception de l'appel.</param>
    /// <returns>Message à afficher, sans détail technique.</returns>
    internal static string GetFailureMessage(Exception exception) => exception switch
    {
        HttpRequestException or TaskCanceledException => SiteUnavailable,
        JsonException => UnreadableResponse,
        UriFormatException or InvalidOperationException => "Adresse du site invalide.",
        _ => "Connexion impossible.",
    };

    private static string GetEmptyBodyMessage(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized => "Connexion expirée. Reconnectez-vous dans les réglages.",
        HttpStatusCode.Forbidden => "Vous n'avez pas le droit de modifier cette fiche.",
        HttpStatusCode.NotFound => "Fiche introuvable sur le site.",
        _ => $"Erreur du site (code {(int)statusCode}).",
    };
}
