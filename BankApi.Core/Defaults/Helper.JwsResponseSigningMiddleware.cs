using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

/// <summary>
/// Signs each response body with a detached ML-DSA-65 JWS (<c>b64=false</c>, RFC 7797 + FIPS 204) in
/// <c>X-JWS-Signature: b64url(header) ".." b64url(signature)</c>; public key from <c>/.well-known/jwks.json</c>.
/// </summary>
public sealed class JwsResponseSigningMiddleware
{
    private readonly RequestDelegate _next;
    private readonly MLDsa _pqKey;

    private static readonly string[] PathsToSkip = [
        $"/v{GlobalConfiguration.ApiMajorVersion}/docs",
        $"/v{GlobalConfiguration.ApiMajorVersion}/openapi",
        $"/v{GlobalConfiguration.ApiMajorVersion}/health"
    ];

    // Constant protected header, encoded once. RFC 7797: signing input = ASCII(b64url(header) + ".") + payload.
    private static readonly string EncProtectedHeader = Base64UrlEncoder.Encode(
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            alg = JwkHelper.AlgName,
            kid = JwkHelper.KeyId,
            b64 = false,
            crit = new[] { "b64" }
        })
    );

    private static readonly byte[] SigningInputPrefix = Encoding.ASCII.GetBytes($"{EncProtectedHeader}.");

    private const int SigLen = 3309;    // ML-DSA-65 signature length (FIPS 204)
    private const int SigEncLen = 4412; // Base64url length for 3309 bytes with no padding (3309 % 3 == 0)

    public JwsResponseSigningMiddleware(RequestDelegate next, MLDsa pqKey)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _pqKey = pqKey ?? throw new ArgumentNullException(nameof(pqKey));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Allocation-free skip check for non-API/health/docs routes
        for (int i = 0; i < PathsToSkip.Length; i++)
        {
            if (context.Request.Path.StartsWithSegments(PathsToSkip[i], StringComparison.OrdinalIgnoreCase))
            {
                await _next(context);
                return;
            }
        }

        // Buffer response body so we can compute the signature over exact raw bytes before forwarding
        Stream originalBodyStream = context.Response.Body;
        await using var memoryStream = new MemoryStream();
        context.Response.Body = memoryStream;

        try
        {
            await _next(context);

            if (memoryStream.Length > int.MaxValue)
                throw new InvalidOperationException("Response body exceeds maximum supported size for signing.");

            int payloadLen = (int)memoryStream.Length;
            ReadOnlySpan<byte> payload = memoryStream.GetBuffer().AsSpan(0, payloadLen);

            // ML-DSA signs one contiguous span -> prefix + payload in a pooled buffer
            int signingInputLen = SigningInputPrefix.Length + payloadLen;
            byte[] signingBuffer = ArrayPool<byte>.Shared.Rent(signingInputLen);
            byte[] sigBuffer = ArrayPool<byte>.Shared.Rent(SigLen);
            int totalHeaderChars = EncProtectedHeader.Length + 2 + SigEncLen;
            char[] headerCharBuffer = ArrayPool<char>.Shared.Rent(totalHeaderChars);

            try
            {
                Span<byte> signingInput = signingBuffer.AsSpan(0, signingInputLen);
                SigningInputPrefix.AsSpan().CopyTo(signingInput);
                payload.CopyTo(signingInput[SigningInputPrefix.Length..]);

                Span<byte> signature = sigBuffer.AsSpan(0, SigLen);
                _pqKey.SignData(signingInput, signature); // Empty context (default)

                // Build detached header format: <header>..<signature>
                Span<char> headerSpan = headerCharBuffer.AsSpan(0, totalHeaderChars);
                EncProtectedHeader.AsSpan().CopyTo(headerSpan);
                headerSpan[EncProtectedHeader.Length] = '.';
                headerSpan[EncProtectedHeader.Length + 1] = '.';

                // Encode straight into the pooled char buffer (fixed length: 3309 % 3 == 0)
                int encodedSigLen = Base64UrlEncoder.Encode(signature, headerSpan[(EncProtectedHeader.Length + 2)..]);
                if (encodedSigLen != SigEncLen)
                    throw new InvalidOperationException($"Unexpected encoded ML-DSA-65 signature length: {encodedSigLen}");

                // Set header only if response headers haven't already been sent to the client
                if (!context.Response.HasStarted)
                {
                    context.Response.Headers["X-JWS-Signature"] = new string(headerSpan);
                }

                // Write buffered payload to the original stream (Body itself is restored by the outer finally)
                if (payloadLen > 0)
                {
                    await originalBodyStream.WriteAsync(memoryStream.GetBuffer().AsMemory(0, payloadLen), context.RequestAborted);
                }
            }
            finally
            {
                // No secrets in these buffers (public signature + response bytes); skip the ~12KB zero-fill per request
                ArrayPool<byte>.Shared.Return(signingBuffer);
                ArrayPool<byte>.Shared.Return(sigBuffer);
                ArrayPool<char>.Shared.Return(headerCharBuffer);
            }
        }
        finally
        {
            // Ensure Response.Body never remains pointed at the disposed MemoryStream
            context.Response.Body = originalBodyStream;
        }
    }
}