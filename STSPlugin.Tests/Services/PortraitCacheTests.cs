using FluentAssertions;
using STSPlugin.Services;
using Xunit;

namespace STSPlugin.Tests.Services;

public sealed class PortraitCacheTests
{
    /// <summary>Fake texture pour les tests — trace les Dispose.</summary>
    private sealed class FakeTexture : IDisposable
    {
        public bool IsDisposed { get; private set; }
        public void Dispose() => IsDisposed = true;
    }

    [Fact]
    public void GetState_NotLoadedByDefault()
    {
        var cache = new PortraitCache<FakeTexture>();
        cache.GetState(Guid.NewGuid()).Should().Be(PortraitState.NotLoaded);
    }

    [Fact]
    public void TryBeginLoad_FromNotLoaded_ReturnsToken()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();

        var token = cache.TryBeginLoad(key);

        token.Should().NotBeNull();
        cache.GetState(key).Should().Be(PortraitState.Loading);
    }

    [Fact]
    public void TryBeginLoad_WhileLoading_ReturnsNull()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();

        cache.TryBeginLoad(key);
        var second = cache.TryBeginLoad(key);

        second.Should().BeNull();
    }

    [Fact]
    public void TryBeginLoad_AfterFailed_ReturnsNull()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();

        var token = cache.TryBeginLoad(key)!.Value;
        cache.SetFailed(key, token);

        // Failed reste en échec — pas de rechargement automatique
        cache.TryBeginLoad(key).Should().BeNull();
        cache.GetState(key).Should().Be(PortraitState.Failed);
    }

    [Fact]
    public void TryBeginLoad_AfterInvalidate_ReturnsToken()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();

        var token = cache.TryBeginLoad(key)!.Value;
        cache.SetFailed(key, token);
        cache.Invalidate(key);

        // Après invalidation, on peut recharger
        cache.TryBeginLoad(key).Should().NotBeNull();
    }

    [Fact]
    public void SetLoaded_SetsStateAndTexture()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();
        var texture = new FakeTexture();
        var token = cache.TryBeginLoad(key)!.Value;

        cache.SetLoaded(key, token, texture);

        cache.GetState(key).Should().Be(PortraitState.Loaded);
        cache.GetTexture(key).Should().BeSameAs(texture);
    }

    [Fact]
    public void SetLoaded_WithStaleToken_QueuesTextureForDispose()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();
        var lateTexture = new FakeTexture();

        // Chargement en cours avec token1
        var token1 = cache.TryBeginLoad(key)!.Value;

        // Invalidation pendant le chargement
        cache.Invalidate(key);

        // Nouveau chargement avec token2
        var token2 = cache.TryBeginLoad(key)!.Value;

        // La texture du chargement obsolète (token1) arrive trop tard
        cache.SetLoaded(key, token1, lateTexture);

        // La texture obsolète est en file de libération
        cache.PendingDisposeCount.Should().Be(1);
        // L'entrée courante est toujours en chargement (token2)
        cache.GetState(key).Should().Be(PortraitState.Loading);

        cache.ProcessDisposeQueue();
        lateTexture.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void SetLoaded_AfterDisposeAll_DisposesImmediately()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();
        var token = cache.TryBeginLoad(key)!.Value;

        cache.DisposeAll();

        var lateTexture = new FakeTexture();
        cache.SetLoaded(key, token, lateTexture);

        lateTexture.IsDisposed.Should().BeTrue();
        cache.GetState(key).Should().Be(PortraitState.NotLoaded);
    }

    [Fact]
    public void SetFailed_WithStaleToken_IsIgnored()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();

        var token1 = cache.TryBeginLoad(key)!.Value;
        cache.Invalidate(key);
        var token2 = cache.TryBeginLoad(key)!.Value;

        // Échec du chargement obsolète — ignoré
        cache.SetFailed(key, token1);

        cache.GetState(key).Should().Be(PortraitState.Loading);
    }

    [Fact]
    public void SetFailed_AfterInvalidate_DoesNotRecreateEntry()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();

        var token1 = cache.TryBeginLoad(key)!.Value;
        cache.Invalidate(key);

        // Échec de l'ancien chargement après invalidation — ne doit pas recréer l'entrée
        cache.SetFailed(key, token1);

        cache.GetState(key).Should().Be(PortraitState.NotLoaded);
        // On peut recharger
        cache.TryBeginLoad(key).Should().NotBeNull();
    }

    [Fact]
    public void SetLoaded_AfterInvalidate_QueuesTextureWithoutRecreatingEntry()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();
        var lateTexture = new FakeTexture();

        var token1 = cache.TryBeginLoad(key)!.Value;
        cache.Invalidate(key);

        // Texture de l'ancien chargement arrive après invalidation
        cache.SetLoaded(key, token1, lateTexture);

        // L'entrée n'est pas recréée
        cache.GetState(key).Should().Be(PortraitState.NotLoaded);
        // La texture est en file de libération
        cache.PendingDisposeCount.Should().Be(1);

        cache.ProcessDisposeQueue();
        lateTexture.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void SetLoaded_ReplacesTexture_QueuesOldForDispose()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();
        var oldTexture = new FakeTexture();
        var newTexture = new FakeTexture();

        var token1 = cache.TryBeginLoad(key)!.Value;
        cache.SetLoaded(key, token1, oldTexture);

        cache.Invalidate(key);
        var token2 = cache.TryBeginLoad(key)!.Value;
        cache.SetLoaded(key, token2, newTexture);

        cache.PendingDisposeCount.Should().Be(1);
        cache.GetTexture(key).Should().BeSameAs(newTexture);

        cache.ProcessDisposeQueue();
        oldTexture.IsDisposed.Should().BeTrue();
        newTexture.IsDisposed.Should().BeFalse();
    }

    [Fact]
    public void Invalidate_RemovesEntryAndQueuesTexture()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key = Guid.NewGuid();
        var texture = new FakeTexture();

        var token = cache.TryBeginLoad(key)!.Value;
        cache.SetLoaded(key, token, texture);
        cache.Invalidate(key);

        cache.GetState(key).Should().Be(PortraitState.NotLoaded);
        cache.PendingDisposeCount.Should().Be(1);

        cache.ProcessDisposeQueue();
        texture.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void ProcessDisposeQueue_DisposesAllPending()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key1 = Guid.NewGuid();
        var key2 = Guid.NewGuid();
        var tex1 = new FakeTexture();
        var tex2 = new FakeTexture();

        var t1 = cache.TryBeginLoad(key1)!.Value;
        var t2 = cache.TryBeginLoad(key2)!.Value;
        cache.SetLoaded(key1, t1, tex1);
        cache.SetLoaded(key2, t2, tex2);
        cache.Invalidate(key1);
        cache.Invalidate(key2);

        cache.PendingDisposeCount.Should().Be(2);
        cache.ProcessDisposeQueue();

        tex1.IsDisposed.Should().BeTrue();
        tex2.IsDisposed.Should().BeTrue();
        cache.PendingDisposeCount.Should().Be(0);
    }

    [Fact]
    public void InvalidateAll_ClearsAllEntriesAndQueuesTextures()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key1 = Guid.NewGuid();
        var key2 = Guid.NewGuid();
        var tex1 = new FakeTexture();
        var tex2 = new FakeTexture();

        var t1 = cache.TryBeginLoad(key1)!.Value;
        var t2 = cache.TryBeginLoad(key2)!.Value;
        cache.SetLoaded(key1, t1, tex1);
        cache.SetLoaded(key2, t2, tex2);

        cache.InvalidateAll();

        cache.GetState(key1).Should().Be(PortraitState.NotLoaded);
        cache.GetState(key2).Should().Be(PortraitState.NotLoaded);
        cache.PendingDisposeCount.Should().Be(2);

        cache.ProcessDisposeQueue();
        tex1.IsDisposed.Should().BeTrue();
        tex2.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void DisposeAll_FreesAllTextures()
    {
        var cache = new PortraitCache<FakeTexture>();
        var key1 = Guid.NewGuid();
        var key2 = Guid.NewGuid();
        var tex1 = new FakeTexture();
        var tex2 = new FakeTexture();

        var t1 = cache.TryBeginLoad(key1)!.Value;
        var t2 = cache.TryBeginLoad(key2)!.Value;
        cache.SetLoaded(key1, t1, tex1);
        cache.SetLoaded(key2, t2, tex2);
        cache.Invalidate(key1); // tex1 en file

        cache.DisposeAll();

        tex1.IsDisposed.Should().BeTrue();
        tex2.IsDisposed.Should().BeTrue();
        cache.GetState(key1).Should().Be(PortraitState.NotLoaded);
        cache.GetState(key2).Should().Be(PortraitState.NotLoaded);
        cache.PendingDisposeCount.Should().Be(0);
    }
}
