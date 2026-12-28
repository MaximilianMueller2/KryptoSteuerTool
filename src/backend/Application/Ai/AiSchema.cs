namespace KryptoSteuer.Application.Ai;

/// <summary>Bausteine für das JSON-Schema, nach dem eine KI antworten muss.</summary>
internal static class AiSchema
{
    public static object Text => new { type = "string" };
    public static object Number => new { type = "number" };
    public static object Integer => new { type = "integer" };
    public static object List(object items) => new { type = "array", items };
    public static Dictionary<string, object> OneOf(params string[] values) => new() { ["type"] = "string", ["enum"] = values };
    public static object Object(object properties) => new { type = "object", properties, required = properties.GetType().GetProperties().Select(p => p.Name).ToArray(), additionalProperties = false };
}
