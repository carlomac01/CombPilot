// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Text;

namespace CombPilot.Core.Extraction;

/// <summary>A StringBuilder that stops accepting text once a character limit is reached.</summary>
internal sealed class BoundedTextBuilder(int maxCharacters)
{
    private readonly StringBuilder _builder = new();

    public bool IsFull => _builder.Length >= maxCharacters;

    public int Length => _builder.Length;

    public void Append(string? text)
    {
        if (string.IsNullOrEmpty(text) || IsFull)
        {
            return;
        }

        var room = maxCharacters - _builder.Length;
        _builder.Append(text.Length <= room ? text : text[..room]);
    }

    public void Append(char value)
    {
        if (!IsFull)
        {
            _builder.Append(value);
        }
    }

    /// <summary>Appends a line break unless the text already ends with one (avoids runs of blank lines).</summary>
    public void EndLine()
    {
        if (_builder.Length > 0 && _builder[^1] != '\n')
        {
            Append('\n');
        }
    }

    public override string ToString() => _builder.ToString();
}

/// <summary>A read-only stream wrapper that fails once more than a set number of bytes has been read.</summary>
/// <remarks>Protects against decompression bombs in ZIP-based Office files, whose declared sizes can be false.</remarks>
internal sealed class LimitedReadStream(Stream inner, long limit) : Stream
{
    private long _read;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => _read;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));

    public override int Read(Span<byte> buffer) => Count(inner.Read(buffer));

    private int Count(int read)
    {
        _read += read;
        if (_read > limit)
        {
            throw new DocumentReadException("A part of the document is larger than the allowed limit.") { Error = ExtractionError.TooLarge };
        }

        return read;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
