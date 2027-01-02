namespace KryptoSteuer.Application.TaxReturns;

/// <summary>Was die Finanzverwaltung nach dem Empfang bestätigt.</summary>
/// <param name="Ticket">Transferticket: der Nachweis, dass die Erklärung angekommen ist.</param>
public sealed record SendReceipt(DateTimeOffset SentAtUtc, string Ticket);

/// <summary>Ob die App selbst absenden kann, und wenn nicht, warum.</summary>
public sealed record DirectSendView(bool Available, string? Reason, SendReceipt? Receipt = null);

/// <summary>
/// Weg zum Finanzamt ohne Umweg über Mein ELSTER. Erlaubt ist er nur mit der amtlichen Bibliothek ERiC und eigener Hersteller-ID
/// (§ 87b, § 87c AO). Wer beides hat, ersetzt <see cref="NotYetRegistered"/>; Ablauf, Prüfung und Oberfläche stehen schon.
/// </summary>
public interface IReturnSender
{
    /// <summary>Warum gerade nicht gesendet werden kann; <c>null</c>, wenn es geht.</summary>
    string? Blocker { get; }

    /// <summary>Sendet genau einmal. Kommt keine eindeutige Bestätigung, wirft es <see cref="TaxReturnException"/>, statt es noch einmal zu versuchen.</summary>
    Task<SendReceipt> SendAsync(TaxReturnView view, CancellationToken cancellationToken);
}

/// <summary>Stand heute: Die App ist nicht als Steuersoftware registriert.</summary>
public sealed class NotYetRegistered : IReturnSender
{
    public string Blocker => "Steuersoftware darf erst senden, wenn die Finanzverwaltung ihr eine Hersteller-ID erteilt hat. Diese App hat noch keine.";

    public Task<SendReceipt> SendAsync(TaxReturnView view, CancellationToken cancellationToken) => throw new TaxReturnException(Blocker, conflict: true);
}
