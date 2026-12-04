using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

/// <summary>Registers <c>/.well-known/jwks.json</c> exposing the ML-DSA-65 signing key (RFC 9964).</summary>
public static class JwkHelper
{
    public const string AlgName = "ML-DSA-65";
    public const string KeyId = "bank-api-pqc-2026-1";

    /// <summary>Creates an ML-DSA-65 key pair (load from a secure source in production) and registers the JWKS endpoint.</summary>
    public static WebApplication MapJwk(this WebApplication app, out MLDsa pqKey)
    {
        pqKey = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65);

        var keySet = new
        {
            keys = new[] { BuildJwk(pqKey) }
        };

        app.MapGet("/.well-known/jwks.json", () => TypedResults.Ok(keySet))
            .ExcludeFromDescription()
            .AllowAnonymous();

        return app;
    }

    /// <summary>RFC 9964 JWK: <c>kty: "AKP"</c>, raw public key in <c>pub</c>.</summary>
    public static object BuildJwk(MLDsa pqKey) => new
    {
        kty = "AKP",
        alg = AlgName,
        kid = KeyId,
        pub = Base64UrlEncoder.Encode(pqKey.ExportMLDsaPublicKey())
    };
}
