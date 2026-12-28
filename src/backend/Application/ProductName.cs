namespace KryptoSteuer.Application;

/// <summary>
/// Name der App in Berichten und API. Die Namen von Projekten, Datenbank, Docker-Volumes und Schlüsselring bleiben
/// „KryptoSteuer“: Geänderte Namen würden eine leere Datenbank anlegen und gespeicherte API-Schlüssel unlesbar machen.
/// </summary>
public static class ProductName
{
    public const string Full = "Benouly Financial Assistant";
    public const string Short = "Benouly FA";
}
