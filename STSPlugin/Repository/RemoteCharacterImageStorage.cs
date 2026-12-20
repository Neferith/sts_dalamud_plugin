using Sts.Domain.Character;
using Sts.Domain.Character.DataSources;
using STSPlugin.Auth;
using STSPlugin.UseCases.Auth;
using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace STSPlugin.Repository;

/// <summary>
/// Stockage remote des portraits : HTTP vers l'API STS.
/// Utilisé en mode Remote (connecté à l'API).
/// </summary>
public sealed class RemoteCharacterImageStorage : ICharacterImageStorage
{
    private static readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(15) };

    private readonly string _baseUrl;
    private readonly IGetTokenUseCase _getToken;

    public RemoteCharacterImageStorage(string baseUrl, IGetTokenUseCase getToken)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _getToken = getToken;
    }

    /// <inheritdoc/>
    public async Task SaveAsync(Guid characterId, Stream stream, string extension)
    {
        var token = await _getToken.ExecuteAsync();
        if (token is null)
            throw new InvalidOperationException("Non connecté à l'API.");

        var url = $"{_baseUrl}/api/characters/{characterId}/image";

        using var content = new MultipartFormDataContent();
        using var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType =
            new MediaTypeHeaderValue(GetContentType(extension));
        content.Add(fileContent, "file", $"portrait{extension}");

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = content,
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            // L'API renvoie {"error":"..."} — extraire le champ error
            var message = ExtractErrorMessage(errorBody) ?? errorBody.Trim('"');
            throw new InvalidOperationException(
                $"Erreur API ({(int)response.StatusCode}) : {message}");
        }
    }

    private static string? ExtractErrorMessage(string json)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("error", out var errorProp))
                return errorProp.GetString();
        }
        catch
        {
            // JSON invalide — retourner null pour fallback
        }
        return null;
    }

    /// <inheritdoc/>
    public async Task<CharacterImage?> OpenReadAsync(Guid characterId)
    {
        // GET anonyme — pas de token nécessaire pour lire une image
        var url = $"{_baseUrl}/api/characters/{characterId}/image";

        using var response = await _httpClient.GetAsync(url);
        if (!response.IsSuccessStatusCode)
            return null;

        // Lire les octets avant de libérer la réponse
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        return new CharacterImage(new MemoryStream(bytes), contentType);
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid characterId)
    {
        // L'API supprime le portrait automatiquement avec la fiche.
        // Ne rien faire ici.
        return Task.CompletedTask;
    }

    private static string GetContentType(string ext) => ext switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "application/octet-stream",
    };
}
