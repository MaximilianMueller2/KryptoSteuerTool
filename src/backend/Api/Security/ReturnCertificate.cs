using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace KryptoSteuer.Api.Security;

/// <summary>
/// Eigenes Zertifikat nur für „localhost“, damit der Browser nach der Anmeldung bei der Bank auf https://localhost/zurueck landen kann (Dienst „zurueck“).
/// Es entsteht auf diesem Rechner und verlässt ihn nie. Es bleibt liegen, damit der Browser nicht nach jedem Update neu warnt.
/// </summary>
public static class ReturnCertificate
{
    public const string CertificateFile = "cert.pem", KeyFile = "key.pem";
    /// <summary>Länger nehmen Browser auch eigene Zertifikate nicht überall an.</summary>
    private const int ValidDays = 820, RenewDays = 30;

    /// <returns>Ob ein neues entstanden ist.</returns>
    public static bool Ensure(string folder, DateTimeOffset now)
    {
        var (certificate, key) = (Path.Combine(folder, CertificateFile), Path.Combine(folder, KeyFile));
        if (IsUsable(certificate, key, now)) return false;

        using var pair = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", pair, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        // Nur für diesen einen Zweck: Es kann keine weiteren Zertifikate ausstellen.
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        using var created = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(ValidDays));

        Directory.CreateDirectory(folder);
        File.WriteAllText(key, pair.ExportPkcs8PrivateKeyPem());
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(key, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.WriteAllText(certificate, created.ExportCertificatePem());
        return true;
    }

    private static bool IsUsable(string certificate, string key, DateTimeOffset now)
    {
        if (!File.Exists(certificate) || !File.Exists(key)) return false;
        try
        {
            using var existing = X509Certificate2.CreateFromPemFile(certificate, key);
            return existing.NotAfter.ToUniversalTime() > now.UtcDateTime.AddDays(RenewDays);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
