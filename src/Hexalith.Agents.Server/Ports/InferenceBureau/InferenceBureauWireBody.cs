using System.Collections.Immutable;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>A bounded, transient body that may be written to a transport stream only once.</summary>
internal sealed class InferenceBureauWireBody : HttpContent
{
    private readonly MemoryStream _buffer = new();
    private int _written;

    private InferenceBureauWireBody()
        => Headers.ContentType = new MediaTypeHeaderValue("application/json");

    /// <summary>Serializes one canonical chat request with no streaming, tools, or caller-selected routing.</summary>
    /// <param name="route">The pre-approved route.</param>
    /// <param name="maxOutputTokens">The exact authorized output reservation.</param>
    /// <param name="messages">Transient authorized message content.</param>
    /// <returns>The owned body, or null for a malformed or over-limit request.</returns>
    internal static InferenceBureauWireBody? Create(
        InferenceBureauRoute route,
        int maxOutputTokens,
        ImmutableArray<InferenceBureauMessage> messages)
    {
        if (messages.IsDefaultOrEmpty || messages.Length > route.RequestByteLimit)
        {
            return null;
        }

        long minimumSize = 0;
        foreach (InferenceBureauMessage message in messages)
        {
            if (message?.Content is null || message.Role is not (InferenceBureauRole.System or InferenceBureauRole.User or InferenceBureauRole.Assistant))
            {
                return null;
            }

            minimumSize += message.Content.Length + 24L;
            if (minimumSize > route.RequestByteLimit)
            {
                return null;
            }
        }

        InferenceBureauWireBody body = new();
        try
        {
            using (Utf8JsonWriter writer = new(body._buffer))
            {
                writer.WriteStartObject();
                writer.WriteString("model", route.Model);
                writer.WriteBoolean("stream", false);
                writer.WriteBoolean("store", false);
                writer.WriteNumber("max_tokens", maxOutputTokens);
                writer.WriteStartArray("messages");
                foreach (InferenceBureauMessage message in messages)
                {
                    writer.WriteStartObject();
                    writer.WriteString("role", message.Role switch
                    {
                        InferenceBureauRole.System => "system",
                        InferenceBureauRole.Assistant => "assistant",
                        _ => "user",
                    });
                    writer.WriteString("content", message.Content);
                    writer.WriteEndObject();
                    writer.Flush();
                    if (body._buffer.Length > route.RequestByteLimit)
                    {
                        break;
                    }
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            if (body._buffer.Length <= route.RequestByteLimit)
            {
                return body;
            }

            body.Dispose();
            return null;
        }
        catch
        {
            body.Dispose();
            throw;
        }
    }

    /// <summary>Checks the versioned tenant-keyed binding without altering the public prepared-attempt digest.</summary>
    /// <param name="tenantDigestKey">The authorized tenant digest key.</param>
    /// <param name="expected">The authorized local wire binding.</param>
    /// <returns>Whether the exact bytes match.</returns>
    internal bool MatchesFingerprint(ReadOnlySpan<byte> tenantDigestKey, string expected)
    {
        using IncrementalHash hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, tenantDigestKey);
        hmac.AppendData("agents/inference-bureau/chat-completions/v1\0"u8);
        hmac.AppendData(_buffer.GetBuffer().AsSpan(0, (int)_buffer.Length));
        Span<byte> actual = stackalloc byte[32];
        hmac.GetHashAndReset(actual);
        return CryptographicOperations.FixedTimeEquals(actual, Convert.FromHexString(expected));
    }

    /// <inheritdoc />
    protected override bool TryComputeLength(out long length)
    {
        length = _buffer.Length;
        return true;
    }

    /// <inheritdoc />
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        => SerializeToStreamAsync(stream, context, CancellationToken.None);

    /// <inheritdoc />
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Interlocked.Exchange(ref _written, 1) != 0)
        {
            throw new InvalidOperationException("The prepared Provider request cannot be sent again.");
        }

        return stream.WriteAsync(
            _buffer.GetBuffer().AsMemory(0, (int)_buffer.Length), cancellationToken).AsTask();
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            CryptographicOperations.ZeroMemory(_buffer.GetBuffer());
            _buffer.Dispose();
        }

        base.Dispose(disposing);
    }
}
