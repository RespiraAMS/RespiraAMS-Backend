using Respira.ServiceDefaults.Contracts.CQRS;

namespace Respira.Clinical.Application.Features.Diagnosis.ConfirmTreatment
{
    public record ConfirmTreatmentQuery : IQuery
    {
        public required Guid DoctorId { get; set; }
        public required Guid PatientId { get; set; }
        public required Guid DiagnosisId { get; set; }
        public required List<Guid> Medicines { get; set; }
        public string? ReasonForMedicineChoice { get; set; }
    }
}
