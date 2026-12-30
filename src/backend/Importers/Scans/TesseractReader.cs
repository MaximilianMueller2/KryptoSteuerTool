using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using KryptoSteuer.Application;
using KryptoSteuer.Application.TaxReturns.Wages;

namespace KryptoSteuer.Importers.Scans;

/// <summary>
/// Texterkennung mit Tesseract (Apache-2.0) auf dem eigenen Rechner; Seiten einer PDF zeichnet vorher <c>pdftoppm</c> (Poppler). Beide laufen als eigene Programme
/// ohne Netz, bekommen das Bild über die Eingabe und schreiben nichts auf die Platte.
/// </summary>
public sealed class TesseractReader : IScanTextReader
{
    /// <summary>Ein Jahr Abrechnungen mit zwei Seiten je Monat passt hinein.</summary>
    public const int MaxPages = 30;

    /// <summary>Zwei Lesungen: Schwelle 2 (Sauvola) verträgt Schatten auf Fotos, Schwelle 0 (Otsu) liest saubere Scans vollständiger.</summary>
    private static readonly string[] Thresholds = ["2", "0"];

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);
    private static readonly SemaphoreSlim Slots = new(Math.Max(1, Cores.Most - 1));

    public async Task<IReadOnlyList<IReadOnlyList<PdfPageText>>> ReadImageAsync(byte[] image, CancellationToken cancellationToken) =>
        await Task.WhenAll(Thresholds.Select(t => ReadAsync(image, t, cancellationToken)));

    public async Task<IReadOnlyList<IReadOnlyList<PdfPageText>>> ReadPdfAsync(byte[] pdf, int pages, CancellationToken cancellationToken)
    {
        if (pages > MaxPages) throw new ScanException(missing: false);
        var read = await Task.WhenAll(Enumerable.Range(1, pages).Select(async page =>
        {
            var n = page.ToString(CultureInfo.InvariantCulture);
            return await ReadImageAsync(await RunAsync("pdftoppm", ["-r", "300", "-gray", "-png", "-f", n, "-l", n, "-"], pdf, cancellationToken), cancellationToken);
        }));
        return Thresholds.Select((_, i) => (IReadOnlyList<PdfPageText>)read.SelectMany(p => p[i]).ToList()).ToList();
    }

    private static async Task<IReadOnlyList<PdfPageText>> ReadAsync(byte[] image, string threshold, CancellationToken cancellationToken)
    {
        // 1: Aufteilung der Seite und Drehung selbst erkennen.
        var hocr = await RunAsync("tesseract", ["-", "-", "-l", "deu", "--psm", "1", "-c", $"thresholding_method={threshold}", "hocr"], image, cancellationToken);
        try
        {
            return HocrPage.Read(Encoding.UTF8.GetString(hocr));
        }
        catch (System.Xml.XmlException)
        {
            throw new ScanException(missing: false);
        }
    }

    private static async Task<byte[]> RunAsync(string program, string[] arguments, byte[] input, CancellationToken cancellationToken)
    {
        await Slots.WaitAsync(cancellationToken);
        try
        {
            return await StartAsync(program, arguments, input, cancellationToken);
        }
        finally
        {
            Slots.Release();
        }
    }

    private static async Task<byte[]> StartAsync(string program, string[] arguments, byte[] input, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(program) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in arguments) start.ArgumentList.Add(a);
        // Gleichzeitig laufen mehrere Seiten; mehr Kerne je Seite machen es nicht schneller.
        start.Environment["OMP_THREAD_LIMIT"] = "1";

        using var process = new Process { StartInfo = start };
        try
        {
            process.Start();
        }
        catch (Win32Exception)
        {
            throw new ScanException(missing: true);
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Patience);
        try
        {
            using var output = new MemoryStream();
            // Meldungen des Programms könnten Inhalte nennen und werden deshalb gelesen, aber nie protokolliert.
            var reading = Task.WhenAll(process.StandardOutput.BaseStream.CopyToAsync(output, limit.Token), process.StandardError.BaseStream.CopyToAsync(Stream.Null, limit.Token));
            try
            {
                await process.StandardInput.BaseStream.WriteAsync(input, limit.Token);
                process.StandardInput.Close();
            }
            catch (IOException)
            {
                // Das Programm hat das Bild abgelehnt und schon aufgehört zu lesen; der Endwert unten sagt es.
            }

            await reading;
            await process.WaitForExitAsync(limit.Token);
            return process.ExitCode == 0 && output.Length > 0 ? output.ToArray() : throw new ScanException(missing: false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ScanException(missing: false);
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }
}
