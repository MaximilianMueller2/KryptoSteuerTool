using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using KryptoSteuer.Application.Social;

namespace KryptoSteuer.Api.Social;

/// <summary>Liest die Listen (RSS 2.0) amtlicher Quellen. Aufbau bei Fed und EZB geprüft am 30.12.2026.</summary>
public sealed class FeedSource(IHttpClientFactory http, IConfiguration configuration) : IFeedSource
{
    public const string ClientName = "feeds";

    private static readonly XmlReaderSettings Safe = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, Async = true };

    public async Task<IReadOnlyList<SocialItem>> ReadAsync(OfficialFeed feed, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.CreateClient(ClientName).GetAsync(Address(feed), cancellationToken);
            if (!response.IsSuccessStatusCode) throw new SocialException($"{feed.Name}: Neue Mitteilungen lassen sich gerade nicht abrufen.");
            using var reader = XmlReader.Create(await response.Content.ReadAsStreamAsync(cancellationToken), Safe);
            var page = await XDocument.LoadAsync(reader, LoadOptions.None, cancellationToken);
            return [.. page.Descendants("item").Select(i => Item(feed, i)).OfType<SocialItem>().DistinctBy(i => i.Id).OrderByDescending(i => i.AtUtc)];
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new SocialException($"{feed.Name} ist gerade nicht erreichbar.", ex);
        }
        catch (XmlException ex)
        {
            throw new SocialException($"{feed.Name}: Die Liste der Mitteilungen ist gerade nicht lesbar.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SocialException($"{feed.Name} hat nicht rechtzeitig geantwortet.", ex);
        }
    }

    /// <summary><c>Social:FeedUrl</c> ersetzt den Server, etwa in Tests.</summary>
    private Uri Address(OfficialFeed feed) => configuration["Social:FeedUrl"] is { Length: > 0 } other ? new(new Uri(other), new Uri(feed.Url).AbsolutePath) : new(feed.Url);

    /// <returns><c>null</c> ohne Überschrift oder Zeitpunkt und bei Verweisen, die von der Quelle wegführen.</returns>
    private static SocialItem? Item(OfficialFeed feed, XElement item)
    {
        var title = string.Join(' ', (item.Element("title")?.Value ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (title.Length == 0 || !Uri.TryCreate(item.Element("link")?.Value.Trim(), UriKind.Absolute, out var link) || link.Scheme != Uri.UriSchemeHttps || link.Host != new Uri(feed.Site).Host) return null;
        if (!DateTimeOffset.TryParse(item.Element("pubDate")?.Value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)) return null;
        var url = $"https://{link.Host}{link.PathAndQuery.Replace("//", "/", StringComparison.Ordinal)}";
        if (url.Length > 500 || feed.Only.Length > 0 && !feed.Only.Any(p => url.Contains(p, StringComparison.Ordinal))) return null;
        return new($"{feed.Id}/{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(url)))[..40]}", at.ToUniversalTime(), title, url);
    }
}
