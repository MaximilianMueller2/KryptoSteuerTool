namespace KryptoSteuer.Application.Exchanges;

/// <summary>Eine Angabe, die der Nutzer beim Verbinden einträgt.</summary>
/// <param name="Name">Name in der Anfrage: <c>apiKey</c>, <c>secret</c> oder <c>passphrase</c>.</param>
/// <param name="Label">Bezeichnung, wie sie beim Anbieter steht.</param>
/// <param name="Secret">Wird beim Eintippen verdeckt.</param>
/// <param name="Lines">Mehrzeilig, z. B. ein privater Schlüssel (PEM).</param>
public sealed record KeyField(string Name, string Label, bool Secret = true, bool Lines = false)
{
    public const string ApiKeyName = "apiKey", SecretName = "secret", PassphraseName = "passphrase";

    public static readonly IReadOnlyList<KeyField> KeyAndSecret = [new(ApiKeyName, "API-Key", Secret: false), new(SecretName, "Secret")];
}

/// <summary>Ergebnis der Prüfung eines Keys.</summary>
/// <param name="AccountType">Kontoart oder Plattform, die der Anbieter nennt.</param>
/// <param name="Warnings">Zum Beispiel, wenn der Key mehr darf als lesen.</param>
/// <param name="Identifier">Kennung des Kontos beim Anbieter; wird übernommen, wenn noch keine eingetragen ist.</param>
public sealed record KeyCheck(string? AccountType, IReadOnlyList<string> Warnings, string? Identifier = null);

/// <summary>
/// Börse, die mit einem Key verbunden wird. Sie beschreibt selbst, welche Angaben sie braucht; Endpunkte und Formular entstehen daraus. Jede muss den gemeinsamen
/// Prüfsatz bestehen (<c>ExchangeContract</c> in den Tests).
/// </summary>
public interface IKeyConnector : IExchangeConnector
{
    IReadOnlyList<KeyField> Fields => KeyField.KeyAndSecret;

    /// <summary>Prüft den Key mit einem lesenden Aufruf und speichert ihn verschlüsselt. Abgelehnte Keys werden nicht gespeichert.</summary>
    /// <param name="values">Angaben nach <see cref="KeyField.Name"/>.</param>
    Task<KeyCheck> ConnectAsync(Guid accountId, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken);
}

/// <summary>Die geprüften Angaben: vollständig und ohne Leerzeichen am Rand.</summary>
public sealed record KeyValues(string ApiKey, string Secret, string Passphrase = "")
{
    public static KeyValues Of(IReadOnlyList<KeyField> fields, IReadOnlyDictionary<string, string> values)
    {
        string Value(string name) => values.GetValueOrDefault(name)?.Trim() ?? "";
        if (fields.Any(f => Value(f.Name).Length == 0))
            throw new ExchangeSyncException($"{string.Join(", ", fields.SkipLast(1).Select(f => f.Label))} und {fields[^1].Label} sind Pflicht.");
        return new(Value(KeyField.ApiKeyName), Value(KeyField.SecretName), Value(KeyField.PassphraseName));
    }

    /// <summary>Manche Börse wiederholt den Key in ihrer Fehlermeldung; in Oberfläche, Datenbank und Log hat er nichts zu suchen.</summary>
    public string Hide(string message) =>
        new[] { ApiKey, Secret, Passphrase }.Where(s => s.Length > 3).Aggregate(message, (text, s) => text.Replace(s, "…", StringComparison.Ordinal));
}

/// <summary>Eine Börse hat die Anfrage abgelehnt; die Meldung darf der Nutzer sehen.</summary>
public abstract class ExchangeApiException(string message) : Exception(message);
