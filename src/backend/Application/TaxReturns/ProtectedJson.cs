using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using KryptoSteuer.Application.Secrets;

namespace KryptoSteuer.Application.TaxReturns;

/// <summary>Persönliche Angaben als JSON, immer verschlüsselt.</summary>
public sealed class ProtectedJson(ISecretProtector protector)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public string Write<T>(T value) => protector.Protect(JsonSerializer.Serialize(value, Json));

    public T Read<T>(string encrypted) where T : class =>
        TryRead<T>(encrypted) ?? throw new TaxReturnException(
            "Die gespeicherten Angaben lassen sich nicht entschlüsseln. Der Schlüsselring fehlt oder wurde ersetzt (siehe docs/07-betrieb.md).", conflict: true);

    public T? TryRead<T>(string encrypted) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(protector.Unprotect(encrypted), Json);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
