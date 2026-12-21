namespace SceneLog.Tests.Fakes;

/// <summary>
/// Flux qui échoue après un nombre d'octets écrits : simule un disque qui lâche
/// en cours d'écriture pour éprouver le rollback d'AppendEntriesAsync.
/// </summary>
public sealed class FailingStream : Stream
{
    private readonly Stream _inner;
    private int _bytesBeforeFailure;

    public FailingStream(Stream inner, int bytesBeforeFailure)
    {
        _inner = inner;
        _bytesBeforeFailure = bytesBeforeFailure;
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_bytesBeforeFailure <= 0)
            throw new IOException("Échec d'écriture simulé (disque plein).");

        if (buffer.Length > _bytesBeforeFailure)
        {
            await _inner.WriteAsync(buffer[.._bytesBeforeFailure], cancellationToken);
            _bytesBeforeFailure = 0;
            throw new IOException("Échec d'écriture simulé (disque plein).");
        }

        _bytesBeforeFailure -= buffer.Length;
        await _inner.WriteAsync(buffer, cancellationToken);
    }

    public override Task FlushAsync(CancellationToken cancellationToken) => _inner.FlushAsync(cancellationToken);
    public override bool CanRead => _inner.CanRead;
    public override bool CanSeek => _inner.CanSeek;
    public override bool CanWrite => _inner.CanWrite;
    public override long Length => _inner.Length;
    public override long Position { get => _inner.Position; set => _inner.Position = value; }
    public override void Flush() => _inner.Flush();
    public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
    public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
    public override void SetLength(long value) => _inner.SetLength(value);
    public override void Write(byte[] buffer, int offset, int count) => _inner.Write(buffer, offset, count);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _inner.Dispose();
        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await _inner.DisposeAsync();
        await base.DisposeAsync();
    }
}
