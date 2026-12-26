using System;
using System.Net;
using System.Text.Json;

namespace STSPlugin.Repository;

/// <summary>Construit les messages d'erreur renvoyés par l'API.</summary>
internal static class ApiErrors
{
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

    private static string GetEmptyBodyMessage(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized => "Connexion expirée. Reconnectez-vous dans les réglages.",
        HttpStatusCode.Forbidden => "Vous n'avez pas le droit de modifier cette fiche.",
        HttpStatusCode.NotFound => "Fiche introuvable sur le site.",
        _ => $"Erreur du site (code {(int)statusCode}).",
    };
}
