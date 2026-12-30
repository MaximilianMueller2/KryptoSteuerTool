namespace KryptoSteuer.Application.TaxReturns;

/// <summary>Erkennt hochgeladene Belege am Inhalt, nie an der Endung.</summary>
public static class TaxFiles
{
    public static bool IsPdf(byte[] content) => content.AsSpan(0, Math.Min(content.Length, 1024)).IndexOf("%PDF-"u8) >= 0;

    /// <summary>JPG, PNG, TIFF und WebP. HEIC von iPhones liest die Texterkennung nicht.</summary>
    public static string? ImageType(ReadOnlySpan<byte> c) =>
        c.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? "image/jpeg"
        : c.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) ? "image/png"
        : c.StartsWith("II*\0"u8) || c.StartsWith("MM\0*"u8) ? "image/tiff"
        : c.Length > 12 && c.StartsWith("RIFF"u8) && c[8..12].SequenceEqual("WEBP"u8) ? "image/webp" : null;

    public static bool IsHeic(byte[] c) => c.Length > 12 && c.AsSpan(4, 4).SequenceEqual("ftyp"u8) && (c.AsSpan(8, 3).SequenceEqual("hei"u8) || c.AsSpan(8, 3).SequenceEqual("mif"u8));

    /// <summary>Was sich als Beleg aufheben lässt, auch wenn die App es nicht lesen kann.</summary>
    public static bool Accepts(byte[] content) => IsPdf(content) || ImageType(content) is not null || IsHeic(content);

    public static string ContentType(byte[] content) => ImageType(content) ?? (IsHeic(content) ? "image/heic" : "application/pdf");

    public static string Extension(byte[] content) => ContentType(content) switch { "image/jpeg" => "jpg", "image/png" => "png", "image/tiff" => "tif", "image/webp" => "webp", "image/heic" => "heic", _ => "pdf" };

    /// <summary>Dateiname ohne Pfad und ohne Zeichen, die ein Archiv oder Windows nicht verträgt.</summary>
    public static string Clean(string name)
    {
        var clean = string.Concat(Path.GetFileName(name.Replace('\\', '/')).Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' or ' ' ? c : '_')).Trim(' ', '.');
        return clean.Length == 0 ? "beleg" : clean;
    }
}
