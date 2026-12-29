namespace KryptoSteuer.Application.Finance.Advice;

/// <summary>Wovon jemand lebt.</summary>
public enum WorkKind { Employee, CivilServant, SelfEmployed, Student, Retired, None }

/// <param name="Dependants">Jemand ist auf dieses Einkommen angewiesen, etwa Kinder.</param>
/// <param name="Home">Eigene Wohnung oder eigenes Haus.</param>
/// <param name="Car">Eigenes Auto oder Motorrad.</param>
public sealed record LifeFacts(WorkKind Work, bool Dependants, bool Home, bool Car);

/// <summary>Freiwillige Angaben zur Beratung. Liegen nur verschlüsselt in der Datenbank und gehen nie einzeln an eine KI.</summary>
/// <param name="Risk">Antworten auf die fünf Fragen zum Risiko.</param>
/// <param name="Level">Selbst gewählte Stufe; geht vor.</param>
/// <param name="Crypto">Selbst gewählter Anteil an Krypto, 0,05 = 5 %.</param>
/// <param name="Reviewed">Wann der Blick auf Monat, Vierteljahr oder Jahr zuletzt erledigt war.</param>
/// <param name="Covers">Ob eine Versicherung da ist; fehlt sie hier, weiß es die App nur aus den Umsätzen.</param>
public sealed record AdviceNotes(LifeFacts? Life = null, IReadOnlyDictionary<CoverKind, bool>? Covers = null, RiskAnswers? Risk = null, MixLevel? Level = null, decimal? Crypto = null,
    IReadOnlyDictionary<ReviewSpan, DateOnly>? Reviewed = null)
{
    public static readonly AdviceNotes Empty = new();
}
