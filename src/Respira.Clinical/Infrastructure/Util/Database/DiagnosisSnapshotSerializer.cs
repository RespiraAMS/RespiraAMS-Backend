using System.Text.Json;
using System.Text.Json.Serialization;

namespace Respira.Clinical.Infrastructure.Util.Database
{
    /// <summary>
    /// Serializes diagnosis snapshot value objects stored in jsonb columns.
    /// Snapshots deliberately use concrete typed models (no object-valued fields
    /// and no polymorphic hierarchies), so PostgreSQL jsonb key reordering does
    /// not affect deserialization.
    /// </summary>
    public static class DiagnosisSnapshotSerializer
    {
        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter() }
        };

        public static string Serialize<T>(T value)
        {
            return JsonSerializer.Serialize(value, Options);
        }

        public static T Deserialize<T>(string json)
        {
            return JsonSerializer.Deserialize<T>(json, Options)
                ?? throw new JsonException($"Snapshot JSON payload deserialized to null for {typeof(T).Name}.");
        }
    }
}
