namespace CasaEngine.Framework.Audio.Streaming;

/// <summary>
/// A read-only, seekable view on the range <c>[offset, offset + length)</c> of another stream. Position 0 is the first
/// byte of the range, <see cref="Length"/> is the length of the range, and a seek never leaves the range: this is how a
/// <see cref="WavStreamReader"/> reads a wav stored inside a larger file (a container section, an archive entry) as if
/// it were a file of its own.
/// </summary>
/// <remarks>
/// The inner stream must be readable and seekable. The view keeps its own position and moves the inner stream to the
/// right place before every read, so it does not depend on where the inner stream was left. As with any stream, a
/// position past the end is allowed and a read there returns 0. Reads allocate nothing.
/// </remarks>
public sealed class WindowedReadStream : Stream
{
    private readonly Stream _inner;
    private readonly long _offset;
    private readonly long _length;
    private readonly bool _ownsInner;

    private long _position;
    private bool _isDisposed;

    /// <param name="inner">The stream holding the range.</param>
    /// <param name="offset">Offset of the range in <paramref name="inner"/>, in bytes.</param>
    /// <param name="length">Length of the range, in bytes.</param>
    /// <param name="ownsInner">True to dispose <paramref name="inner"/> with the view.</param>
    /// <exception cref="ArgumentException">The inner stream is not readable or not seekable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The offset or the length is negative, or the range ends after the end of the inner stream.
    /// </exception>
    public WindowedReadStream(Stream inner, long offset, long length, bool ownsInner = true)
    {
        ArgumentNullException.ThrowIfNull(inner);

        if (!inner.CanRead)
        {
            throw new ArgumentException("The inner stream must be readable.", nameof(inner));
        }

        if (!inner.CanSeek)
        {
            throw new ArgumentException("The inner stream must be seekable.", nameof(inner));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        if (offset > inner.Length - length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(length),
                length,
                $"The range [{offset}, {offset + length}) ends after the end of the inner stream ({inner.Length} bytes).");
        }

        _inner = inner;
        _offset = offset;
        _length = length;
        _ownsInner = ownsInner;
    }

    public override bool CanRead => !_isDisposed;

    public override bool CanSeek => !_isDisposed;

    public override bool CanWrite => false;

    /// <summary>Length of the range, in bytes.</summary>
    public override long Length
    {
        get
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            return _length;
        }
    }

    /// <summary>Position in the range, 0 being its first byte. Setting it never moves the inner stream.</summary>
    public override long Position
    {
        get
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            return _position;
        }
        set
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _position = value;
        }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        var remaining = _length - _position;
        if (remaining <= 0 || buffer.Length == 0)
        {
            return 0;
        }

        var wanted = (int)Math.Min(buffer.Length, remaining);

        var innerPosition = _offset + _position;
        if (_inner.Position != innerPosition)
        {
            _inner.Position = innerPosition;
        }

        var read = _inner.Read(buffer[..wanted]);
        _position += read;
        return read;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        long target;
        switch (origin)
        {
            case SeekOrigin.Begin:
                target = offset;
                break;
            case SeekOrigin.Current:
                target = _position + offset;
                break;
            case SeekOrigin.End:
                target = _length + offset;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(origin), origin, "Unknown seek origin.");
        }

        if (target < 0)
        {
            throw new IOException("An attempt was made to move the position before the beginning of the range.");
        }

        _position = target;
        return _position;
    }

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException("The view is read-only.");

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("The view is read-only.");

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_isDisposed)
        {
            _isDisposed = true;

            if (_ownsInner)
            {
                _inner.Dispose();
            }
        }

        base.Dispose(disposing);
    }
}
