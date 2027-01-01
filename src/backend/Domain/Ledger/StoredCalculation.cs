namespace KryptoSteuer.Domain.Ledger;

/// <summary>Ergebnis einer aufwendigen Rechnung aus öffentlichen Marktdaten. So rechnet ein Neustart nicht alles noch einmal. Sagt nichts über den Nutzer.</summary>
public sealed class StoredCalculation
{
    public required string Key { get; init; }

    /// <summary>Kennung der Angaben, aus denen es entstand. Passt sie nicht mehr, wird neu gerechnet.</summary>
    public required string Inputs { get; set; }

    public required string Result { get; set; }
}
