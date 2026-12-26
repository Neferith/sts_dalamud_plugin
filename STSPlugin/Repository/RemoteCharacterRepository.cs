using Sts.Domain.Character;
using STSPlugin.Auth;
using STSPlugin.UseCases.Auth;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace STSPlugin.Repository;

/// <summary>
/// Implémentation distante de <see cref="ICharacterRepository"/>.
/// Appelle l'API STS via HTTP en injectant le JWT obtenu via <see cref="IGetTokenUseCase"/>.
/// </summary>
public class RemoteCharacterRepository : ICharacterRepository
{
    private const string UnreadableResponseMessage = "Réponse du site illisible. Réessayez dans un moment.";
    private const string SiteUnavailableMessage = "Site injoignable. Réessayez dans un moment.";

    private static readonly HttpClient SharedHttpClient = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly JsonSerializerOptions JsonOptions = JsonSerializerOptions.Web;

    private readonly string _baseUrl;
    private readonly IGetTokenUseCase _getToken;
    private readonly AuthState _authState;
    private readonly HttpClient _httpClient;

    /// <param name="baseUrl">URL de base de l'API (ex : https://api.nlrp.fr). Sans slash final.</param>
    /// <param name="getToken">Use case fournissant un JWT valide.</param>
    /// <param name="authState">État d'authentification — fournit le UserId pour le filtrage.</param>
    public RemoteCharacterRepository(string baseUrl, IGetTokenUseCase getToken, AuthState authState)
        : this(baseUrl, getToken, authState, SharedHttpClient)
    {
    }

    /// <summary>Initialise le repository avec un client HTTP fourni pour les tests.</summary>
    /// <param name="baseUrl">URL de base de l'API, sans slash final.</param>
    /// <param name="getToken">Use case fournissant un JWT valide.</param>
    /// <param name="authState">État d'authentification partagé.</param>
    /// <param name="httpClient">Client HTTP à utiliser.</param>
    internal RemoteCharacterRepository(
        string baseUrl, IGetTokenUseCase getToken, AuthState authState, HttpClient httpClient)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _getToken = getToken;
        _authState = authState;
        _httpClient = httpClient;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Character>> GetAllAsync()
    {
        var url = $"{_baseUrl}/api/characters";
        var token = await _getToken.ExecuteAsync();
        using var response = await SendAsync(HttpMethod.Get, url, token);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                ApiErrors.GetMessage(response.StatusCode, errorBody));
        }

        var all = await ReadListAsync(response);

        // Filtrer sur le UserId du joueur connecté — le plugin n'affiche que ses propres fiches
        return _authState.UserId is { } userId
            ? all.Where(c => c.UserId == userId).ToList()
            : all;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Character>> GetByUserIdAsync(Guid userId)
    {
        // L'API retourne déjà uniquement les fiches de l'utilisateur connecté
        // pour les membres — GetAllAsync suffit.
        return await GetAllAsync();
    }

    /// <inheritdoc/>
    public async Task<Character?> GetByIdAsync(Guid id)
    {
        var token = await _getToken.ExecuteAsync();
        return await GetByIdAsync(id, token);
    }

    /// <inheritdoc/>
    public async Task SaveAsync(Character character)
    {
        var token = await _getToken.ExecuteAsync();
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Non connecté à l'API.");

        // Détermine si c'est une création ou une mise à jour
        // en vérifiant si la fiche existe déjà côté API
        var existing = await GetByIdAsync(character.Id, token, useApiErrors: true);

        if (existing is null)
        {
            // Création — POST avec le body minimal attendu par l'API
            using var response = await SendAsync(
                HttpMethod.Post,
                $"{_baseUrl}/api/characters",
                token,
                new { name = character.Name, rank = (int)character.RankKey });

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                throw new InvalidOperationException(
                    ApiErrors.GetMessage(response.StatusCode, errorBody));
            }
        }
        else
        {
            // Mise à jour — PUT avec la fiche complète
            using var response = await SendAsync(
                HttpMethod.Put,
                $"{_baseUrl}/api/characters/{character.Id}",
                token,
                character);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                throw new InvalidOperationException(
                    ApiErrors.GetMessage(response.StatusCode, errorBody));
            }
        }
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(Guid id)
    {
        var token = await _getToken.ExecuteAsync();
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Non connecté à l'API.");

        using var response = await SendAsync(
            HttpMethod.Delete, $"{_baseUrl}/api/characters/{id}", token);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                ApiErrors.GetMessage(response.StatusCode, errorBody));
        }
    }

    private static async Task<List<Character>> ReadListAsync(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<List<Character>>(JsonOptions) ?? [];
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(UnreadableResponseMessage, ex);
        }
    }

    private async Task<Character?> GetByIdAsync(
        Guid id, string? token, bool useApiErrors = false)
    {
        using var response = await SendAsync(
            HttpMethod.Get, $"{_baseUrl}/api/characters/{id}", token);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        if (useApiErrors && !response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                ApiErrors.GetMessage(response.StatusCode, errorBody));
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Character>(JsonOptions);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType(), options: JsonOptions);

        try
        {
            return await _httpClient.SendAsync(request);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException(SiteUnavailableMessage, ex);
        }
        catch (TaskCanceledException ex)
        {
            throw new InvalidOperationException(SiteUnavailableMessage, ex);
        }
    }
}
