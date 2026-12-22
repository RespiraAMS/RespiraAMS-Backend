using Respira.Clinical.Application.Features.Diagnosis.ConfirmTreatment;

namespace Respira.Clinical.API.Dtos
{
    public record ConfirmTreatmentRequestDto
    {
        public required Guid PatientId { get; set; }
        public required Guid DiagnosisId { get; set; }
        public required List<Guid> Medicines { get; set; }
        public string? ReasonForMedicineChoice { get; set; }

        public ConfirmTreatmentQuery ToQuery(Guid doctorId)
        {
            return new ConfirmTreatmentQuery
            {
                DoctorId = doctorId,
                PatientId = PatientId,
                DiagnosisId = DiagnosisId,
                Medicines = Medicines,
                ReasonForMedicineChoice = ReasonForMedicineChoice
            };
        }
    }
}
