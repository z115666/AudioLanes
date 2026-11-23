using System.Security.Cryptography;

namespace AudioLanes.Core.Updates;

/// <summary>Verifies the detached ECDSA P-256 / SHA-256 signature of the update manifest.</summary>
public static class ManifestVerifier
{
    public const string NotConfiguredMarker = "NOT-CONFIGURED";

    public static bool IsConfigured(string? publicKeyPem) =>
        !string.IsNullOrWhiteSpace(publicKeyPem)
        && !publicKeyPem.Contains(NotConfiguredMarker, StringComparison.Ordinal)
        && publicKeyPem.Contains("BEGIN PUBLIC KEY", StringComparison.Ordinal);

    /// <param name="data">Exact manifest bytes as downloaded.</param>
    /// <param name="signatureBase64">Base64 of the DER (RFC 3279) signature produced by <c>openssl dgst -sha256 -sign</c>.</param>
    /// <param name="publicKeyPem">SubjectPublicKeyInfo PEM of the release key.</param>
    public static bool Verify(ReadOnlySpan<byte> data, string signatureBase64, string publicKeyPem)
    {
        if (!IsConfigured(publicKeyPem) || string.IsNullOrWhiteSpace(signatureBase64))
        {
            return false;
        }

        byte[] signature;
        try
        {
            signature = Convert.FromBase64String(signatureBase64.Trim());
        }
        catch (FormatException)
        {
            return false;
        }

        if (signature.Length is < 8 or > 256)
        {
            return false;
        }

        try
        {
            using var key = ECDsa.Create();
            key.ImportFromPem(publicKeyPem);
            if (key.KeySize != 256)
            {
                return false; // pinned to P-256
            }

            return key.VerifyData(data, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Reads the public key embedded in this assembly (replaced by scripts/New-UpdateSigningKey.ps1).</summary>
    public static string LoadEmbeddedPublicKey()
    {
        using var stream = typeof(ManifestVerifier).Assembly.GetManifestResourceStream("AudioLanes.Core.Updates.update-public-key.pem");
        if (stream is null)
        {
            return NotConfiguredMarker;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
