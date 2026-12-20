using System;
using System.Collections.Generic;

namespace STSPlugin.Services;

/// <summary>
/// État d'une entrée de cache de portrait.
/// </summary>
public enum PortraitState
{
    /// <summary>Pas encore demandé de chargement.</summary>
    NotLoaded,
    /// <summary>Chargement en cours en arrière-plan.</summary>
    Loading,
    /// <summary>Texture chargée et disponible.</summary>
    Loaded,
    /// <summary>Échec du chargement (404, erreur réseau…). Reste en échec jusqu'à Invalidate.</summary>
    Failed,
}

/// <summary>
/// Cache thread-safe de textures de portraits, indépendant de Dalamud.
/// Générique sur le type de texture (contrainte : IDisposable).
///
/// Utilise un Dictionary protégé par un lock unique — suffisant pour un fil UI
/// et quelques téléchargements en arrière-plan.
///
/// Gère :
/// - Les états de chargement par clé (NotLoaded → Loading → Loaded | Failed)
/// - Une file d'attente de textures à libérer (traitée depuis le fil UI)
/// - La protection contre les chargements obsolètes (numéro de version)
/// - L'invalidation et la libération complète
/// </summary>
/// <typeparam name="TTexture">Type de texture, doit être IDisposable.</typeparam>
public sealed class PortraitCache<TTexture> where TTexture : IDisposable
{
    private sealed record CacheEntry(PortraitState State, TTexture? Texture, long Version);

    private readonly object _lock = new();
    private readonly Dictionary<Guid, CacheEntry> _entries = new();
    private readonly Queue<TTexture> _disposeQueue = new();
    private long _nextVersion;
    private bool _disposed;

    /// <summary>Nombre d'entrées en file d'attente de libération.</summary>
    public int PendingDisposeCount
    {
        get { lock (_lock) return _disposeQueue.Count; }
    }

    /// <summary>
    /// Retourne l'état courant d'une entrée, ou NotLoaded si absente.
    /// </summary>
    public PortraitState GetState(Guid key)
    {
        lock (_lock)
            return _entries.TryGetValue(key, out var entry) ? entry.State : PortraitState.NotLoaded;
    }

    /// <summary>
    /// Retourne la texture si l'entrée est chargée, null sinon.
    /// </summary>
    public TTexture? GetTexture(Guid key)
    {
        lock (_lock)
            return _entries.TryGetValue(key, out var entry) && entry.State == PortraitState.Loaded
                ? entry.Texture
                : default;
    }

    /// <summary>
    /// Marque une entrée comme « chargement en cours ».
    /// Retourne un jeton (numéro de version) si le chargement doit démarrer (depuis NotLoaded),
    /// null sinon (Loading, Loaded ou Failed — un Failed reste en échec jusqu'à Invalidate).
    /// </summary>
    public long? TryBeginLoad(Guid key)
    {
        lock (_lock)
        {
            if (_disposed) return null;

            if (!_entries.TryGetValue(key, out var existing))
            {
                var token = ++_nextVersion;
                _entries[key] = new CacheEntry(PortraitState.Loading, default, token);
                return token;
            }

            // Ne recharger que depuis NotLoaded. Failed reste en échec.
            if (existing.State == PortraitState.NotLoaded)
            {
                var token = ++_nextVersion;
                _entries[key] = new CacheEntry(PortraitState.Loading, default, token);
                return token;
            }

            return null;
        }
    }

    /// <summary>
    /// Marque une entrée comme chargée avec sa texture, si le jeton correspond encore.
    /// Si le jeton est obsolète ou l'entrée absente, la texture est mise en file de libération.
    /// Si le cache est libéré, la texture est libérée immédiatement.
    /// </summary>
    public void SetLoaded(Guid key, long token, TTexture texture)
    {
        lock (_lock)
        {
            if (_disposed)
            {
                texture.Dispose();
                return;
            }

            if (!_entries.TryGetValue(key, out var existing))
            {
                // Entrée supprimée (invalidation) — libérer la texture arrivée trop tard
                _disposeQueue.Enqueue(texture);
                return;
            }

            if (existing.Version != token || existing.State != PortraitState.Loading)
            {
                // Chargement obsolète — libérer la texture arrivée trop tard
                _disposeQueue.Enqueue(texture);
                return;
            }

            // Remplacer l'ancienne texture si elle existe
            if (existing.Texture is not null && !ReferenceEquals(existing.Texture, texture))
                _disposeQueue.Enqueue(existing.Texture);

            _entries[key] = new CacheEntry(PortraitState.Loaded, texture, token);
        }
    }

    /// <summary>
    /// Marque une entrée comme en échec, si le jeton correspond encore.
    /// Si l'entrée a été supprimée, ne rien faire.
    /// </summary>
    public void SetFailed(Guid key, long token)
    {
        lock (_lock)
        {
            if (_disposed) return;

            if (!_entries.TryGetValue(key, out var existing))
                return; // Entrée supprimée — ne pas recréer

            if (existing.Version == token && existing.State == PortraitState.Loading)
                _entries[key] = new CacheEntry(PortraitState.Failed, default, token);
        }
    }

    /// <summary>
    /// Invalide une entrée : la texture est mise en file de libération,
    /// l'état repasse à NotLoaded. Permet de recharger.
    /// </summary>
    public void Invalidate(Guid key)
    {
        lock (_lock)
        {
            if (_entries.Remove(key, out var entry) && entry.Texture is not null)
                _disposeQueue.Enqueue(entry.Texture);
        }
    }

    /// <summary>
    /// Invalide toutes les entrées : les textures sont mises en file de libération.
    /// Utile lors d'une bascule de mode (local ↔ remote).
    /// </summary>
    public void InvalidateAll()
    {
        lock (_lock)
        {
            foreach (var entry in _entries.Values)
                if (entry.Texture is not null)
                    _disposeQueue.Enqueue(entry.Texture);
            _entries.Clear();
        }
    }

    /// <summary>
    /// Traite la file de libération : dispose toutes les textures en attente.
    /// À appeler depuis le fil UI.
    /// </summary>
    public void ProcessDisposeQueue()
    {
        lock (_lock)
        {
            while (_disposeQueue.Count > 0)
                _disposeQueue.Dequeue().Dispose();
        }
    }

    /// <summary>
    /// Libère immédiatement toutes les textures (cachées et en file).
    /// Après cet appel, toute texture qui arrive est libérée immédiatement.
    /// À appeler au Dispose du plugin.
    /// </summary>
    public void DisposeAll()
    {
        lock (_lock)
        {
            _disposed = true;

            foreach (var entry in _entries.Values)
                entry.Texture?.Dispose();
            _entries.Clear();

            while (_disposeQueue.Count > 0)
                _disposeQueue.Dequeue().Dispose();
        }
    }
}
