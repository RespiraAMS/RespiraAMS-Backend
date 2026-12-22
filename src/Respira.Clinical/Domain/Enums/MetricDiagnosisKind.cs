using System.Text.Json.Serialization;

namespace Respira.Clinical.Domain.Enums
{
    /// <summary>
    /// Identifies how a severity metric was evaluated.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum MetricDiagnosisKind
    {
        Score,
        MajorMinor
    }
}
