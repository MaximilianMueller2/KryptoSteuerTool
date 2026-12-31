using System.Globalization;
using System.Net;
using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using KryptoSteuer.Application.Social;

namespace KryptoSteuer.Api.Social;

/// <summary>Öffentliche Vorschau eines Telegram-Kanals (<c>t.me/s/name</c>), wie sie jeder Browser ohne Konto zeigt. Aufbau der Seite geprüft am 26.12.2026.</summary>
public sealed class TelegramSource(IHttpClientFactory http) : IChannelSource
{
    public const string ClientName = "telegram";

    /// <summary>Eine Seite enthält rund 20 Beiträge; mehr als drei Seiten zurück geht die App nicht.</summary>
    private const int Pages = 3;

    public async Task<ChannelPage?> ReadAsync(string handle, string? knownId, DateTimeOffset from, CancellationToken cancellationToken)
    {
        var known = knownId is null ? 0 : Number(knownId);
        (string Handle, string Name)? channel = null;
        var verified = false;
        var items = new Dictionary<long, SocialItem>();
        long? before = null;
        for (var i = 0; i < Pages; i++)
        {
            if (await PageAsync($"/s/{handle}{(before is { } b ? $"?before={b.ToString(CultureInfo.InvariantCulture)}" : "")}", cancellationToken) is not { } html) break;
            var page = new HtmlParser().ParseDocument(html);
            if (page.QuerySelector(".tgme_channel_info_header_title")?.TextContent.Trim() is not { Length: > 0 } name) break;
            channel ??= (page.QuerySelector(".tgme_channel_info_header_username")?.TextContent.Trim().TrimStart('@') is { Length: > 0 } own ? own : handle, name.Length > 200 ? name[..200] : name);
            verified |= page.QuerySelector(".tgme_channel_info_header_labels .verified-icon") is not null;
            var posts = page.QuerySelectorAll(".tgme_widget_message[data-post]").Select(m => (Id: m.GetAttribute("data-post")!, At: At(m), Message: m)).Where(p => p.At is not null).ToList();
            foreach (var p in posts)
                if (p.At >= from && Number(p.Id) > known && Text(p.Message, channel.Value.Handle) is { Length: > 0 } text) items[Number(p.Id)] = new($"{channel.Value.Handle}/{Number(p.Id)}", p.At!.Value, text);
            if (posts.Count == 0 || posts[0].At < from || Number(posts[0].Id) <= known) break;
            before = Number(posts[0].Id);
        }

        return channel is { } c ? new(c.Handle, c.Name, [.. items.OrderByDescending(p => p.Key).Select(p => p.Value)], verified) : null;
    }

    private static long Number(string id) => long.TryParse(id[(id.LastIndexOf('/') + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;

    private static DateTimeOffset? At(IElement message) =>
        DateTimeOffset.TryParse(message.QuerySelector(".tgme_widget_message_date time")?.GetAttribute("datetime"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at.ToUniversalTime() : null;

    /// <summary>Reiner Text mit Zeilenumbrüchen, ohne den Verweis des Kanals auf sich selbst am Ende. Leer bei Bildern ohne Text und bei weitergeleiteten Beiträgen.</summary>
    private static string Text(IElement message, string handle)
    {
        if (message.QuerySelector(".tgme_widget_message_forwarded_from") is not null || message.QuerySelector(".js-message_text") is not { } body) return "";
        var text = new StringBuilder();
        foreach (var node in body.Descendants())
        {
            if (node is IText t) text.Append(t.Data);
            else if (node is IElement { LocalName: "br" }) text.Append('\n');
        }

        var result = text.ToString().Trim();
        return result.EndsWith("\n@" + handle, StringComparison.OrdinalIgnoreCase) ? result[..^(handle.Length + 1)].TrimEnd() : result;
    }

    /// <returns><c>null</c>, wenn Telegram statt der Vorschau nur auf den Kanal verweist.</returns>
    private async Task<string?> PageAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.CreateClient(ClientName).GetAsync(path, cancellationToken);
            if (response.IsSuccessStatusCode) return await response.Content.ReadAsStringAsync(cancellationToken);
            if ((int)response.StatusCode is >= 300 and < 400 or 404) return null;
            throw new SocialException(response.StatusCode == HttpStatusCode.TooManyRequests ? "Telegram nimmt gerade keine weiteren Abfragen an. Versuche es später noch einmal." : "Telegram ist gerade gestört. Versuche es später noch einmal.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new SocialException("Telegram ist nicht erreichbar. Besteht eine Internetverbindung?", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SocialException("Telegram hat nicht rechtzeitig geantwortet. Versuche es später noch einmal.", ex);
        }
    }
}
