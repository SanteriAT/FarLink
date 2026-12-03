using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Etayhteys.Core;

/// <summary>TLS-varmenne, sormenjälki ja salasanan haaste–vastaus (sama kuin Python-versiossa).</summary>
public static class Security
{
    public const int Pbkdf2Iterations = 300_000;

    public static X509Certificate2 EnsureServerCert()
    {
        var path = Path.Combine(Store.DataDir, "server_cert.pfx");
        if (!File.Exists(path))
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var req = new CertificateRequest("CN=Paikallinen etayhteys", key, HashAlgorithmName.SHA256);
            var now = DateTimeOffset.UtcNow;
            using var cert = req.CreateSelfSigned(now.AddDays(-1), now.AddDays(3650));
            Directory.CreateDirectory(Store.DataDir);
            File.WriteAllBytes(path, cert.Export(X509ContentType.Pfx));
        }
        return X509CertificateLoader.LoadPkcs12FromFile(path, null, X509KeyStorageFlags.UserKeySet);
    }

    public static string Fingerprint(byte[] der) => Convert.ToHexStringLower(SHA256.HashData(der));

    public static string Pretty(string fp) =>
        string.Join(":", Enumerable.Range(0, fp.Length / 2).Select(i => fp.Substring(i * 2, 2))).ToUpperInvariant();

    public static PasswordRecord NewPasswordRecord(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return new PasswordRecord
        {
            Salt = Convert.ToHexStringLower(salt),
            Iterations = Pbkdf2Iterations,
            Key = Convert.ToHexStringLower(DeriveKey(password, salt, Pbkdf2Iterations)),
        };
    }

    public static byte[] DeriveKey(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, 32);

    /// <summary>Todiste sidotaan palvelimen varmenteeseen, joten välistävetohyökkäys ei onnistu.</summary>
    public static string MakeProof(byte[] key, byte[] nonce, string serverFp)
    {
        var msg = Encoding.ASCII.GetBytes("etayhteys-v1|").Concat(nonce).Concat(Convert.FromHexString(serverFp)).ToArray();
        return Convert.ToHexStringLower(HMACSHA256.HashData(key, msg));
    }

    public static bool VerifyProof(byte[] key, byte[] nonce, string serverFp, string? proof)
    {
        if (proof is null) return false;
        var expected = Encoding.ASCII.GetBytes(MakeProof(key, nonce, serverFp));
        var given = Encoding.ASCII.GetBytes(proof);
        return CryptographicOperations.FixedTimeEquals(expected, given);
    }
}
