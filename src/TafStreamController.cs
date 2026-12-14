using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.Taf;

internal static class TafLinks
{
    public const int HeaderSize = 4096;

    public static string Sign(string path, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(path)));
    }

    public static string BuildUrl(string baseUrl, string path, string secret) =>
        $"{baseUrl.TrimEnd('/')}/TafImporter/Stream?file={Base64Url.EncodeToString(Encoding.UTF8.GetBytes(path))}&sig={Sign(path, secret)}";
}

internal sealed class OffsetStream : Stream
{
    private readonly Stream _inner;
    private readonly long _offset;

    public OffsetStream(Stream inner, long offset)
    {
        _inner = inner;
        _offset = offset;
        _inner.Position = offset;
    }

    public override bool CanRead => true;
    public override bool CanSeek => _inner.CanSeek;
    public override bool CanWrite => false;
    public override long Length => _inner.Length - _offset;

    public override long Position
    {
        get => _inner.Position - _offset;
        set => _inner.Position = value + _offset;
    }

    public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
    public override int Read(Span<byte> buffer) => _inner.Read(buffer);
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        _inner.ReadAsync(buffer, offset, count, cancellationToken);
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        _inner.ReadAsync(buffer, cancellationToken);

    public override long Seek(long offset, SeekOrigin origin) => origin switch
    {
        SeekOrigin.Begin => _inner.Seek(offset + _offset, SeekOrigin.Begin) - _offset,
        SeekOrigin.Current => _inner.Seek(offset, SeekOrigin.Current) - _offset,
        _ => _inner.Seek(offset, SeekOrigin.End) - _offset
    };

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing) _inner.Dispose();
        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await _inner.DisposeAsync();
        await base.DisposeAsync();
    }
}

[ApiController]
[Route("TafImporter")]
public sealed class TafStreamController : ControllerBase
{
    [HttpGet("Stream")]
    [AllowAnonymous]
    public IActionResult Stream([FromQuery] string? file, [FromQuery] string? sig)
    {
        var secret = Plugin.Instance?.Configuration.Secret;
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(file) || string.IsNullOrEmpty(sig))
            return NotFound();

        string path;
        try
        {
            path = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(file));
        }
        catch (FormatException)
        {
            return NotFound();
        }

        var expected = Encoding.UTF8.GetBytes(TafLinks.Sign(path, secret));
        if (!CryptographicOperations.FixedTimeEquals(expected, Encoding.UTF8.GetBytes(sig)))
            return NotFound();
        if (!path.EndsWith(".taf", StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(path))
            return NotFound();

        var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
        if (input.Length <= TafLinks.HeaderSize)
        {
            input.Dispose();
            return NotFound();
        }

        return File(new OffsetStream(input, TafLinks.HeaderSize), "audio/ogg", enableRangeProcessing: true);
    }
}
