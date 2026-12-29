using System.Text.RegularExpressions;
using KryptoSteuer.Application.Exchanges;
using NBitcoin;
using NBitcoin.DataEncoders;

namespace KryptoSteuer.Importers.Wallets;

public enum WalletNetwork { Bitcoin, Ethereum, Solana }

/// <summary>Öffentliche Adresse einer Wallet oder, bei Bitcoin, der öffentliche Kontoschlüssel (xpub), aus dem alle Adressen des Kontos folgen. Beides erlaubt nur das Ansehen.</summary>
public sealed partial record WalletAddress(WalletNetwork Network, string Text, bool IsKey = false)
{
    private const string NeverSecret = "Gib so etwas nirgends ein, auch nicht hier: Wer es kennt, kann dein Geld ausgeben. Die App braucht nur die öffentliche Adresse. Gespeichert wurde nichts.";

    /// <summary>Öffentliche Kontoschlüssel: xpub, ypub (SegWit) und zpub (Native SegWit).</summary>
    private static readonly Dictionary<string, ScriptPubKeyType?> KeyVersions = new() { ["0488b21e"] = null, ["049d7cb2"] = ScriptPubKeyType.SegwitP2SH, ["04b24746"] = ScriptPubKeyType.Segwit };

    /// <summary>Erkennt das Netz an der Form. Geheimes weist die App ab, ohne es zu wiederholen.</summary>
    /// <exception cref="ExchangeSyncException">Keine gültige öffentliche Adresse.</exception>
    public static WalletAddress Parse(string? input)
    {
        var text = input?.Trim() ?? "";
        if (Words().Count(text) >= 11) throw new ExchangeSyncException($"Das sieht nach einer Seed-Phrase aus. {NeverSecret}");
        if (PrivateKey(text)) throw new ExchangeSyncException($"Das sieht nach einem privaten Schlüssel aus. {NeverSecret}");
        if (Hex40().IsMatch(text)) return new(WalletNetwork.Ethereum, text);
        if (KeyVersion(text) is { } version)
            return KeyVersions.ContainsKey(version) ? new(WalletNetwork.Bitcoin, text, true)
                : throw new ExchangeSyncException("Diesen Kontoschlüssel kennt die App nicht. Es gehen xpub, ypub und zpub von Bitcoin, aber keine Wallets mit mehreren Unterschriften.");
        try
        {
            return new(WalletNetwork.Bitcoin, BitcoinAddress.Create(text, NBitcoin.Network.Main).ToString());
        }
        catch (FormatException)
        {
            return Base58(text) is { Length: 32 } ? new(WalletNetwork.Solana, text)
                : throw new ExchangeSyncException("Diese Adresse erkennt die App nicht. Es gehen Bitcoin, Ethereum und Solana; prüfe auch, ob sie vollständig ist.");
        }
    }

    /// <summary>Adresse Nummer <paramref name="index"/> des Kontos; <paramref name="chain"/> 0 zum Empfangen, 1 für Wechselgeld.</summary>
    public string Derive(ScriptPubKeyType type, int chain, int index)
    {
        var raw = Encoders.Base58Check.DecodeData(Text);
        Convert.FromHexString("0488b21e").CopyTo(raw, 0);
        return new BitcoinExtPubKey(Encoders.Base58Check.EncodeData(raw), NBitcoin.Network.Main).ExtPubKey.Derive((uint)chain).Derive((uint)index).PubKey.GetAddress(type, NBitcoin.Network.Main).ToString();
    }

    /// <summary>Art der Adressen laut Schlüssel; ein „xpub“ sagt sie nicht.</summary>
    public ScriptPubKeyType? KeyType() => KeyVersions[KeyVersion(Text)!];

    private static string? KeyVersion(string text) => text.Length is > 105 and < 115 && Checked(text) is { Length: 78 } raw ? Convert.ToHexString(raw, 0, 4).ToLowerInvariant() : null;

    private static bool PrivateKey(string text) =>
        Hex64().IsMatch(text) || ExtendedSecret().IsMatch(text)
        // WIF: Kennung 0x80 mit 32 Byte, mit oder ohne Zusatz. Phantom und andere geben Solana-Schlüssel als 64 Byte aus.
        || Checked(text) is { Length: 33 or 34 } wif && wif[0] == 0x80 || Base58(text) is { Length: 64 };

    private static byte[]? Checked(string text)
    {
        try { return Encoders.Base58Check.DecodeData(text); }
        catch (FormatException) { return null; }
    }

    private static byte[]? Base58(string text)
    {
        try { return text.Length is > 0 and < 120 ? Encoders.Base58.DecodeData(text) : null; }
        catch (FormatException) { return null; }
    }

    [GeneratedRegex(@"\S+")] private static partial Regex Words();
    [GeneratedRegex("^0x[0-9a-fA-F]{40}$")] private static partial Regex Hex40();
    [GeneratedRegex("^(0x)?[0-9a-fA-F]{64}$")] private static partial Regex Hex64();
    [GeneratedRegex("^[a-zA-Z]prv[a-zA-Z0-9]{50,}$")] private static partial Regex ExtendedSecret();
}
