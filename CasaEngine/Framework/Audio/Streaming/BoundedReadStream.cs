namespace CasaEngine.Framework.Audio.Streaming;

/// <summary>
/// A read-only, seekable view on a byte range of another stream. Position 0 is the first byte of the range and
/// <see cref="Length"/> is the length of the range, so a reader that expects a file to start at byte 0
/// (<see cref="WavStreamReader"/>) can read a file stored inside a container without copying it.
/// </summary>
/// <remarks>
/// The view keeps its own position and seeks the inner stream before every read, so the inner stream can be moved by
/// others between two reads. Reads never go past the end of the range. Nothing is allocated after construction.
/// </remarks>
public sealed class BoundedReadStream : Stream
{
    private readonly Stream _inner;
    private readonly long _offset;
    private readonly long _length;
    private readonly bool _leaveOpen;

    private long _position;
    private bool _isDisposed;

    /// <param name="inner">A readable, seekable stream.</param>
    /// <param name="offset">Start of the range in <paramref name="inner"/>.</param>
    /// <param name="length">Length of the range.</param>
    /// <param name="leaveOpen">False to dispose <paramref name="inner"/> with this view.</param>
    /// <exception cref="ArgumentException">The inner stream cannot read or seek.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The range is negative or not inside the inner stream.</exception>
    public BoundedReadStream(Stream inner, long offset, long length, bool leaveOpen = true)
    {
        ArgumentNullException.ThrowIfNull(inner);

        if (!inner.CanRead || !inner.CanSeek)
        {
            throw new ArgumentException("The inner stream must be readable and seekable.", nameof(inner));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        if (offset > inner.Length || length > inner.Length - offset)
        {
            throw new ArgumentOutOfRangeException(
                nameof(length),
                $"The range [{offset}, {offset + length}) is outside the {inner.Length} byte stream.");
        }

        _inner = inner;
        _offset = offset;
        _length = length;
        _leaveOpen = leaveOpen;
    }

    public override bool CanRead => !_isDisposed;

    public override bool CanSeek => !_isDisposed;

    public override bool CanWrite => false;

    public override long Length
    {
        get
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            return _length;
        }
    }

    public override long Position
    {
        get
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            return _position;
        }
        set => Seek(value, SeekOrigin.Begin);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBuffer(buffer, offset, count);
        return Read(new Span<byte>(buffer, offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        var wanted = (int)Math.Min(buffer.Length, _length - _position);
        if (wanted <= 0)
        {
            return 0;
        }

        _inner.Seek(_offset + _position, SeekOrigin.Begin);
        var read = _inner.Read(buffer[..wanted]);
        _position += read;
        return read;
    }

    /// <summary>Moves inside the range; a position outside <c>[0, Length]</c> is refused.</summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        var target = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => _length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin), origin, null),
        };

        if (target < 0 || target > _length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "The position is outside the byte range.");
        }

        _position = target;
        return _position;
    }

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_isDisposed && !_leaveOpen)
        {
            _inner.Dispose();
        }

        _isDisposed = true;
        base.Dispose(disposing);
    }

    private static void ValidateBuffer(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        if (offset > buffer.Length - count)
        {
            throw new ArgumentException("The requested range is outside the buffer.");
        }
    }
}
