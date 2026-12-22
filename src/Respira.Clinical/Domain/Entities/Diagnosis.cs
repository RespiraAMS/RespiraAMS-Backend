using Respira.Clinical.Domain.Models;

namespace Respira.Clinical.Domain.Entities
{
    /// <summary>
    /// Immutable snapshot of a diagnosis performed by a doctor. It deliberately
    /// does not inherit <see cref="Respira.ServiceDefaults.Models.Base"/> because
    /// a diagnosis is create-only and must never be updated or soft-deleted.
    /// </summary>
    public class Diagnosis
    {
        public Guid Id { get; init; }
        public required Guid DoctorId { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
        public required ClinicalPictureSnapshot ClinicalPicture { get; init; }
        public required DiagnosisResultSnapshot DiagnosisResult { get; init; }
    }
}
