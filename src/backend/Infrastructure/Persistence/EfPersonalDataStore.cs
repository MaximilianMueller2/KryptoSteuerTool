using System.Collections;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using KryptoSteuer.Application.Privacy;
using KryptoSteuer.Application.Secrets;
using KryptoSteuer.Application.TaxReturns;
using KryptoSteuer.Domain.Ledger;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace KryptoSteuer.Infrastructure.Persistence;

public sealed class EfPersonalDataStore(AppDbContext db, ISecretProtector secrets, SeriesCache series, QuoteCache quotes, BankMoveBundle bundle) : IPersonalDataStore
{
    private const string Prefix = "Encrypted";
    private const int FlushAt = 1 << 16;
    /// <summary>Umlaute sollen auch in einem einfachen Editor lesbar sein; die Datei landet nie in einer Webseite.</summary>
    private static readonly JsonWriterOptions Readable = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private const string ReadMe = """
        Alles, was Benouly über dich gespeichert hat

        daten/        je Tabelle eine JSON-Datei, lesbar mit jedem Texteditor
        dateien/      die Exporte deiner Börsen, Banken und Broker, so wie du sie hochgeladen hast oder wie sie abgerufen wurden
        lohnbelege/   Gehaltsabrechnungen und Lohnsteuerbescheinigungen

        Verschlüsselte Angaben stehen hier im Klartext. Bewahre die Datei deshalb sicher auf und gib sie nicht weiter.
        Schlüssel und Passwörter zu Börsen, Banken und Diensten fehlen absichtlich. Öffentliche Kurse und Marktdaten fehlen auch.
        Steht bei einer Angabe „nicht lesbar“, fehlt der App der Schlüssel dazu, zum Beispiel nach einer unvollständigen Wiederherstellung.
        """;

    public async Task<IReadOnlyList<StoredGroup>> CountAsync(CancellationToken cancellationToken)
    {
        var result = new List<StoredGroup>();
        foreach (var (group, (counted, encrypted)) in PersonalTables.Shown)
        {
            var count = 0;
            foreach (var type in counted) count += await RowsOf(type).CountAsync(cancellationToken);
            result.Add(new(group, count, encrypted));
        }

        return result;
    }

    public async Task<IReadOnlyList<StoredAccess>> AccessesAsync(CancellationToken cancellationToken) =>
        await (from c in db.ExchangeCredentials.AsNoTracking()
               join a in db.Accounts on c.AccountId equals a.Id
               orderby a.Name, c.CreatedAtUtc
               select new StoredAccess(a.Id, a.Name, c.Provider, c.CreatedAtUtc, c.LastSyncAtUtc)).ToListAsync(cancellationToken);

    public async Task ExportAsync(Stream target, CancellationToken cancellationToken)
    {
        await using var zip = await ZipArchive.CreateAsync(target, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, cancellationToken);
        await using (var text = new StreamWriter(await zip.CreateEntry("LIESMICH.txt").OpenAsync(cancellationToken))) await text.WriteAsync(ReadMe.AsMemory(), cancellationToken);

        foreach (var type in PersonalTables.Own.Keys)
        {
            var entity = db.Model.FindEntityType(type)!;
            await using var stream = await zip.CreateEntry($"daten/{entity.GetTableName()}.json", CompressionLevel.Fastest).OpenAsync(cancellationToken);
            await using var json = new Utf8JsonWriter(stream, Readable);
            json.WriteStartArray();
            await foreach (var row in RowsOf(type).AsAsyncEnumerable().WithCancellation(cancellationToken))
            {
                json.WriteStartObject();
                foreach (var property in entity.GetProperties())
                    if (property.PropertyInfo is { } info) Write(json, row, property, info.GetValue(row));
                json.WriteEndObject();
                if (json.BytesPending > FlushAt) await json.FlushAsync(cancellationToken);
            }

            json.WriteEndArray();
        }

        // Erst nach den Tabellen: Ein ZIP lässt sich nur einen Eintrag nach dem anderen schreiben.
        await foreach (var run in db.ImportRuns.AsNoTracking().OrderBy(r => r.CreatedAtUtc).AsAsyncEnumerable().WithCancellation(cancellationToken))
            await AddAsync(zip, $"dateien/{run.CreatedAtUtc:yyyy-MM-dd}-{run.Id.ToString("N")[..8]}-{Clean(run.FileName)}", run.Content, cancellationToken);
        await foreach (var document in db.WageDocuments.AsNoTracking().OrderBy(d => d.CreatedAtUtc).AsAsyncEnumerable().WithCancellation(cancellationToken))
            if (FileOf(document.EncryptedFile) is { } file)
                await AddAsync(zip, $"lohnbelege/{document.CreatedAtUtc:yyyy-MM-dd}-{document.Id.ToString("N")[..8]}.{TaxFiles.Extension(file)}", file, cancellationToken);
        await foreach (var receipt in db.TaxReceipts.AsNoTracking().OrderBy(r => r.CreatedAtUtc).AsAsyncEnumerable().WithCancellation(cancellationToken))
            if (FileOf(receipt.EncryptedFile) is { } file)
                await AddAsync(zip, $"steuerbelege/{receipt.CreatedAtUtc:yyyy-MM-dd}-{receipt.Id.ToString("N")[..8]}.{TaxFiles.Extension(file)}", file, cancellationToken);
    }

    public async Task EraseAsync(CancellationToken cancellationToken)
    {
        // Ohne CASCADE: Hinge eine nicht genannte Tabelle daran, bricht die Datenbank ab, statt sie still mitzuleeren.
        var tables = string.Join(", ", PersonalTables.Own.Keys.Select(t => $"\"{db.Model.FindEntityType(t)!.GetTableName()}\""));
        var own = new List<string>();
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
#pragma warning disable EF1002 // Tabellennamen stammen aus dem eigenen Modell, nie aus einer Eingabe.
            await db.Database.ExecuteSqlRawAsync($"TRUNCATE {tables}", cancellationToken);
#pragma warning restore EF1002
            foreach (var prefix in PersonalTables.OwnSeries)
            {
                own.AddRange(await db.MarketSeries.Where(p => p.Series.StartsWith(prefix)).Select(p => p.Series).Distinct().ToListAsync(cancellationToken));
                await db.MarketSeries.Where(p => p.Series.StartsWith(prefix)).ExecuteDeleteAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }

        bundle.Drop();
        foreach (var id in own) series.Drop(id);
        foreach (var prefix in PersonalTables.OwnSeries) quotes.Drop(prefix);
        db.ChangeTracker.Clear();
    }

    private IQueryable<object> RowsOf(Type type) =>
        ((IQueryable<object>)typeof(DbContext).GetMethod(nameof(DbContext.Set), 1, [])!.MakeGenericMethod(type).Invoke(db, null)!).AsNoTracking();

    private void Write(Utf8JsonWriter json, object row, IProperty property, object? value)
    {
        if (property.Name.StartsWith(Prefix, StringComparison.Ordinal))
        {
            // Zugänge bleiben zurück. Nur die Adressen einer Wallet sind selbst eine Angabe der Person.
            if (row is ServiceSecret || (row is ExchangeCredential c && (c.Provider != "wallet" || property.Name != nameof(ExchangeCredential.EncryptedPassphrase)))) return;
            // Die Datei liegt als eigene Datei im ZIP.
            if (row is WageDocument or TaxReceipt && property.Name == nameof(WageDocument.EncryptedFile)) return;
            json.WritePropertyName(row is ExchangeCredential ? "Addresses" : property.Name[Prefix.Length..]);
            WriteText(json, Decrypt(value as string));
            return;
        }

        if (value is byte[]) return;
        json.WritePropertyName(property.Name);
        switch (value)
        {
            case null: json.WriteNullValue(); break;
            case string text when property.Name.EndsWith("Json", StringComparison.Ordinal): WriteText(json, text); break;
            case string text: json.WriteStringValue(text); break;
            case bool flag: json.WriteBooleanValue(flag); break;
            case decimal number: json.WriteNumberValue(number); break;
            case double number when double.IsFinite(number): json.WriteNumberValue(number); break;
            case int number: json.WriteNumberValue(number); break;
            case long number: json.WriteNumberValue(number); break;
            case DateTimeOffset time: json.WriteStringValue(time); break;
            case DateOnly day: json.WriteStringValue(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); break;
            case Guid id: json.WriteStringValue(id); break;
            case IEnumerable list: json.WriteStringValue(string.Join(", ", list.Cast<object>())); break;
            default: json.WriteStringValue(Convert.ToString(value, CultureInfo.InvariantCulture)); break;
        }
    }

    /// <summary>Gespeichertes JSON wird Teil der Datei, statt als Zeichenkette mit lauter Anführungszeichen darin zu stehen.</summary>
    private static void WriteText(Utf8JsonWriter json, string? text)
    {
        try
        {
            if (text is null) json.WriteNullValue();
            else using (var document = JsonDocument.Parse(text)) document.RootElement.WriteTo(json);
        }
        catch (JsonException)
        {
            json.WriteStringValue(text);
        }
    }

    private string? Decrypt(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        try
        {
            return secrets.Unprotect(value);
        }
        catch (CryptographicException)
        {
            return "nicht lesbar";
        }
    }

    private byte[]? FileOf(string encrypted)
    {
        try
        {
            using var json = JsonDocument.Parse(secrets.Unprotect(encrypted));
            return json.RootElement.EnumerateObject().First().Value.GetBytesFromBase64();
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static string Clean(string name) => string.Concat(Path.GetFileName(name.Replace('\\', '/')).Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));

    private static async Task AddAsync(ZipArchive zip, string name, byte[] content, CancellationToken cancellationToken)
    {
        await using var stream = await zip.CreateEntry(name).OpenAsync(cancellationToken);
        await stream.WriteAsync(content, cancellationToken);
    }
}
