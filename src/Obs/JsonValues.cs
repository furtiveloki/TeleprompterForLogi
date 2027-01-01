namespace Loupedeck.TeleprompterForLogiPlugin.Obs
{
    using System;
    using System.Text.Json;

    /// <summary>
    /// Reads values from JSON that may not be what we expect. A missing value, or one of the wrong
    /// type, is null rather than an exception.
    /// </summary>
    internal static class JsonValues
    {
        public static Boolean TryGet(this JsonElement json, String name, out JsonElement value)
        {
            value = default;
            return json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out value);
        }

        public static String GetText(this JsonElement json, String name) =>
            json.TryGet(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        public static Double? GetNumber(this JsonElement json, String name) =>
            json.TryGet(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && Double.IsFinite(number)
                ? number
                : null;

        public static Boolean? GetBoolean(this JsonElement json, String name) =>
            json.TryGet(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;
    }
}
