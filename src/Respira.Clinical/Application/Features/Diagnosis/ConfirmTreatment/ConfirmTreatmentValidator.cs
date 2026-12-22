using FluentValidation;

namespace Respira.Clinical.Application.Features.Diagnosis.ConfirmTreatment
{
    public class ConfirmTreatmentValidator : AbstractValidator<ConfirmTreatmentQuery>
    {
        public ConfirmTreatmentValidator()
        {
            RuleFor(x => x.DoctorId).NotEmpty().WithMessage("Doctor ID is required");
            RuleFor(x => x.PatientId).NotEmpty().WithMessage("Patient ID is required");
            RuleFor(x => x.DiagnosisId).NotEmpty().WithMessage("Diagnosis ID is required");

            RuleFor(x => x.Medicines)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithMessage("Medicine list cannot be empty")
                .Must(m => m.Distinct().Count() == m.Count)
                .WithMessage("Antibiotic IDs must be distinct");

            RuleForEach(x => x.Medicines).NotEmpty().WithMessage("Antibiotic ID is required");

            // Reason will not be validated here (see ConfirmTreatmentHandler)
        }
    }
}
