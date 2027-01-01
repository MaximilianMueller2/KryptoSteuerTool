using System.Security.Cryptography.X509Certificates;
using FluentAssertions;
using KryptoSteuer.Api.Security;

namespace KryptoSteuer.Api.IntegrationTests;

public sealed class ReturnCertificateTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "zurueck-" + Guid.NewGuid().ToString("N"));
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private string File1(string name) => Path.Combine(_folder, name);

    [Fact]
    public void Das_Zertifikat_gilt_nur_fuer_diesen_Rechner_und_bleibt_bis_kurz_vor_Ablauf_dasselbe()
    {
        ReturnCertificate.Ensure(_folder, Now).Should().BeTrue();
        using (var made = X509Certificate2.CreateFromPemFile(File1(ReturnCertificate.CertificateFile), File1(ReturnCertificate.KeyFile)))
        {
            made.MatchesHostname("localhost").Should().BeTrue();
            made.MatchesHostname("beispiel.example").Should().BeFalse();
            made.Extensions.OfType<X509BasicConstraintsExtension>().Single().CertificateAuthority.Should().BeFalse("sonst ließen sich damit fremde Seiten fälschen");
        }

        var before = File.ReadAllText(File1(ReturnCertificate.CertificateFile));
        ReturnCertificate.Ensure(_folder, Now.AddDays(700)).Should().BeFalse("ein neues hieße eine neue Warnung");
        File.ReadAllText(File1(ReturnCertificate.CertificateFile)).Should().Be(before);
        ReturnCertificate.Ensure(_folder, Now.AddDays(800)).Should().BeTrue();
    }

    [Fact]
    public void Eine_kaputte_Datei_wird_ersetzt()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(File1(ReturnCertificate.CertificateFile), "kaputt");
        File.WriteAllText(File1(ReturnCertificate.KeyFile), "kaputt");
        ReturnCertificate.Ensure(_folder, Now).Should().BeTrue();
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
