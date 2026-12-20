using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;
using Sts.Domain.Character;
using Sts.Domain.Character.DataSources;
using System;
using System.Threading.Tasks;

namespace STSPlugin.Services;

/// <summary>Informations d'affichage d'un portrait.</summary>
/// <param name="Handle">Handle ImGui de la texture.</param>
/// <param name="Width">Largeur native de l'image en pixels.</param>
/// <param name="Height">Hauteur native de l'image en pixels.</param>
public record PortraitInfo(ImTextureID Handle, int Width, int Height);

/// <summary>
/// Service d'affichage des portraits de personnages.
/// Obtient les octets via <see cref="ICharacterImageStorage"/> du mode courant,
/// convertit en textures dans le cache via <see cref="PortraitCache{TTexture}"/>.
/// Ne contient pas de logique HTTP — le stockage s'en charge.
/// </summary>
public sealed class CharacterImageService : IDisposable
{
    private readonly ITextureProvider _textureProvider;
    private readonly IPluginLog _log;
    private readonly PortraitCache<IDalamudTextureWrap> _cache = new();
    private ICharacterImageStorage _storage;

    public CharacterImageService(ITextureProvider textureProvider, ICharacterImageStorage storage, IPluginLog log)
    {
        _textureProvider = textureProvider;
        _storage = storage;
        _log = log;
    }

    /// <summary>
    /// Change le stockage (lors d'une bascule local ↔ remote).
    /// Invalide tout le cache car les images diffèrent entre les modes.
    /// </summary>
    public void SetStorage(ICharacterImageStorage storage)
    {
        _storage = storage;
        _cache.InvalidateAll();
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
    /// Libère toutes les textures. À appeler au Dispose du plugin.
    /// </summary>
    public void Dispose()
    {
        _cache.DisposeAll();
    }

    // ── Privé ─────────────────────────────────────────────────────────────────

    private async Task LoadPortraitAsync(Character character, long token)
    {
        try
        {
            var image = await _storage.OpenReadAsync(character.Id);
            if (image is null)
            {
                _cache.SetFailed(character.Id, token);
                return;
            }

            await using (image.Content)
            {
                var texture = await _textureProvider.CreateFromImageAsync(image.Content);
                _cache.SetLoaded(character.Id, token, texture);
                _log.Debug("[STS] CharacterImageService — portrait chargé pour {0}", character.Name);
            }
        }
        catch (Exception ex)
        {
            _log.Error(ex, "[STS] CharacterImageService — échec chargement portrait {0}", character.Id);
            _cache.SetFailed(character.Id, token);
        }
    }
}
