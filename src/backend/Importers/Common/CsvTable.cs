using System.Globalization;
using System.Text.RegularExpressions;
using KryptoSteuer.Application.Imports;

namespace KryptoSteuer.Importers.Common;

/// <summary>
/// CSV mit Kopfzeile, deren Spalten über ihren Namen gefunden werden. Manche Börsen setzen vor die Kopfzeile ein paar Zeilen mit Titel und Nutzer,
/// und sie benennen Spalten im Lauf der Jahre um.
/// </summary>
internal static partial class CsvTable
{
    /// <summary>So weit unten darf die Kopfzeile höchstens stehen.</summary>
    private const int Preamble = 15;

    public static CsvRow? Header(IEnumerable<CsvRow> rows, params string[][] required) =>
        rows.Take(Preamble).FirstOrDefault(r => required.All(names => IndexOf(r, names) >= 0));

    public static int IndexOf(CsvRow header, params string[] names)
    {
        for (var i = 0; i < header.Fields.Count; i++)
            if (names.Contains(header.Fields[i].Trim(), StringComparer.OrdinalIgnoreCase)) return i;
        return -1;
    }

    public static string Field(CsvRow header, CsvRow row, params string[] names) =>
        IndexOf(header, names) is >= 0 and var i && i < row.Fields.Count ? row.Fields[i].Trim() : "";

    /// <summary>Zahl in englischer Schreibweise, auch mit Tausenderkommas und Währungszeichen. Mehrdeutiges ist ein Fehler, nie geraten; leer heißt nicht angegeben.</summary>
    public static decimal? Amount(string text, string column)
    {
        var plain = Currency().Replace(text, "");
        if (plain.Length == 0) return null;
        if (plain.Contains(',') && !Thousands().IsMatch(plain)) throw new ImportRowException($"Spalte {column}: '{text}' ist nicht eindeutig lesbar.");
        return decimal.TryParse(plain.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : throw new ImportRowException($"Spalte {column}: '{text}' ist keine Zahl.");
    }

    [GeneratedRegex(@"[\s\p{Sc}]")]
    private static partial Regex Currency();

    [GeneratedRegex(@"^[+-]?\d{1,3}(,\d{3})+(\.\d+)?$")]
    private static partial Regex Thousands();
}
