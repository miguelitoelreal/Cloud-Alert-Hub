using System.Text.Json;
using System.Text.Json.Serialization;
using Google.Cloud.Firestore;

namespace MonitoringPlatform.Infrastructure.Persistence.Firebase;

/// <summary>
/// Converts Domain entities to and from Firestore document dictionaries without requiring
/// Firestore attributes on Domain POCOs.
/// </summary>
public static class FirestoreDocumentMapper
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static Dictionary<string, object?> ToDictionary<T>(T entity)
    {
        var json = JsonSerializer.Serialize(entity, JsonOptions);
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"Entity of type {typeof(T).Name} did not serialize to a JSON object.");
        }

        return (Dictionary<string, object?>)ConvertJsonElement(doc.RootElement)!;
    }

    public static T? FromDictionary<T>(IDictionary<string, object> data)
    {
        var normalized = NormalizeFirestoreDictionary(data);
        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        return JsonSerializer.Deserialize<T>(json, JsonOptions);
    }

    private static object? ConvertJsonElement(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject()
                .ToDictionary(p => p.Name, p => ConvertJsonElement(p.Value)),
            JsonValueKind.Array => element.EnumerateArray()
                .Select(ConvertJsonElement)
                .ToList(),
            JsonValueKind.String => ConvertStringOrDateTime(element.GetString()),
            JsonValueKind.Number => element.TryGetInt64(out var l) ? l : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => element.GetRawText(),
        };
    }

    private static object? ConvertStringOrDateTime(string? value)
    {
        if (value is null)
        {
            return null;
        }

        // Preserve ISO-8601 DateTime strings as UTC DateTime so Firestore stores native Timestamps.
        if (value.Length >= 19
            && DateTimeOffset.TryParse(value, out var dto)
            && (value.Contains('T') || value.Contains('Z')))
        {
            return dto.UtcDateTime;
        }

        return value;
    }

    private static Dictionary<string, object?> NormalizeFirestoreDictionary(IDictionary<string, object> source)
    {
        var result = new Dictionary<string, object?>(source.Count);
        foreach (var kvp in source)
        {
            result[kvp.Key] = NormalizeFirestoreValue(kvp.Value);
        }

        return result;
    }

    private static object? NormalizeFirestoreValue(object? value)
    {
        return value switch
        {
            null => null,
            Timestamp ts => ts.ToDateTime().ToUniversalTime(),
            DateTime dt => dt.Kind == DateTimeKind.Utc ? dt : dt.ToUniversalTime(),
            IDictionary<string, object> dict => NormalizeFirestoreDictionary(dict),
            IList<object> list => list.Select(NormalizeFirestoreValue).ToList(),
            _ => value,
        };
    }
}
