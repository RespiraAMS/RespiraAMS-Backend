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
        /// <summary>
        /// Diagnosis ID
        /// </summary>
        public Guid Id { get; init; }
        
        /// <summary>
        /// Doctor ID, the ID of the doctor who performs this diagnosis
        /// </summary>
        public required Guid DoctorId { get; init; }
        
        /// <summary>
        /// Created at timestamp
        /// </summary>
        public DateTimeOffset CreatedAt { get; init; }
        
        /// <summary>
        /// Clinical picture snapshot
        /// </summary>
        public required ClinicalPictureSnapshot ClinicalPicture { get; init; }
        
        /// <summary>
        /// Diagnosis result snapshot
        /// </summary>
        public required DiagnosisResultSnapshot DiagnosisResult { get; init; }
    }
}
