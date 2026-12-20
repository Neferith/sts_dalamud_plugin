using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;
using Sts.Domain.Character;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace STSPlugin.Services;

/// <summary>Informations d'affichage d'un portrait.</summary>
/// <param name="Handle">Handle ImGui de la texture.</param>
/// <param name="Width">Largeur native de l'image en pixels.</param>
/// <param name="Height">Hauteur native de l'image en pixels.</param>
public record PortraitInfo(ImTextureID Handle, int Width, int Height);

/// <summary>
/// Service de chargement et cache des portraits de personnages.
/// Télécharge les images depuis l'API (endpoint anonyme), convertit en textures Dalamud,
/// et gère le cycle de vie via <see cref="PortraitCache{TTexture}"/>.
/// </summary>
public sealed class CharacterImageService : IDisposable
{
    private readonly ITextureProvider _textureProvider;
    private readonly Configuration _config;
    private readonly IPluginLog _log;
    private readonly PortraitCache<IDalamudTextureWrap> _cache = new();
    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly CancellationTokenSource _cts = new();

    public CharacterImageService(ITextureProvider textureProvider, Configuration config, IPluginLog log)
    {
        _textureProvider = textureProvider;
        _config = config;
        _log = log;
    }

    /// <summary>
    /// Retourne les informations du portrait si chargé, null sinon.
    /// Lance le chargement en arrière-plan si nécessaire.
    /// </summary>
    public PortraitInfo? GetPortrait(Character character)
    {
        if (character.ImageUrl is null)
            return null;

        var state = _cache.GetState(character.Id);
        if (state == PortraitState.Loaded)
        {
            var texture = _cache.GetTexture(character.Id);
            return texture is not null
                ? new PortraitInfo(texture.Handle, texture.Width, texture.Height)
                : null;
        }

        // Lancer le chargement en arrière-plan si pas déjà en cours
        var token = _cache.TryBeginLoad(character.Id);
        if (token.HasValue)
        {
            _ = Task.Run(() => LoadPortraitAsync(character, token.Value));
        }

        return null; // Placeholder pendant le chargement
    }

    /// <summary>
    /// Invalide le cache d'un personnage (après upload d'une nouvelle image).
    /// </summary>
    public void Invalidate(Guid characterId) => _cache.Invalidate(characterId);

    /// <summary>
    /// Traite la file de textures à libérer. À appeler depuis le fil UI.
    /// </summary>
    public void ProcessDisposeQueue() => _cache.ProcessDisposeQueue();

    /// <summary>
    /// Libère toutes les textures et annule les chargements en cours.
    /// À appeler au Dispose du plugin.
    /// </summary>
    public void Dispose()
    {
        _cts.Cancel();
        _cache.DisposeAll();
        _httpClient.Dispose();
        _cts.Dispose();
    }

    // ── Privé ─────────────────────────────────────────────────────────────────

    private async Task LoadPortraitAsync(Character character, long token)
    {
        try
        {
            // ImageUrl est relative (/api/characters/{id}/image) — préfixer avec ApiBaseUrl
            var url = $"{_config.ApiBaseUrl.TrimEnd('/')}{character.ImageUrl}";
            _log.Debug("[STS] CharacterImageService — GET {0}", url);

            using var response = await _httpClient.GetAsync(url, _cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                _log.Warning("[STS] CharacterImageService — GET {0} → {1}", url, (int)response.StatusCode);
                _cache.SetFailed(character.Id, token);
                return;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(_cts.Token);
            var texture = await _textureProvider.CreateFromImageAsync(stream);
            _cache.SetLoaded(character.Id, token, texture);
            _log.Debug("[STS] CharacterImageService — portrait chargé pour {0}", character.Name);
        }
        catch (OperationCanceledException)
        {
            // Annulation lors du déchargement du plugin — normal
        }
        catch (Exception ex)
        {
            _log.Error(ex, "[STS] CharacterImageService — échec chargement portrait {0}", character.Id);
            _cache.SetFailed(character.Id, token);
        }
    }
}
