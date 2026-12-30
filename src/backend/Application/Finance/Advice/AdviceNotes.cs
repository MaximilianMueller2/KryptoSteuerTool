namespace KryptoSteuer.Application.Finance.Advice;

/// <summary>
/// Freiwillige Angaben zum Finanzplan. Liegen nur verschlüsselt in der Datenbank und gehen nie an eine KI. Früher standen hier auch Lebenslage, Antworten zum Risiko und eine Stufe beim Anlegen.
/// Die App braucht sie nicht mehr: Sie fallen beim Lesen weg und verschwinden mit dem nächsten Speichern auch aus der Datenbank.
/// </summary>
/// <param name="Reviewed">Wann der Blick auf Monat, Vierteljahr oder Jahr zuletzt erledigt war.</param>
/// <param name="Covers">Ob eine Versicherung da ist; fehlt sie hier, weiß es die App nur aus den Umsätzen.</param>
public sealed record AdviceNotes(IReadOnlyDictionary<CoverKind, bool>? Covers = null, IReadOnlyDictionary<ReviewSpan, DateOnly>? Reviewed = null)
{
    public static readonly AdviceNotes Empty = new();
}
