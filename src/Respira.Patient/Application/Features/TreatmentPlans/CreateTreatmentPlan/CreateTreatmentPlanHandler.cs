using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Respira.Patient.Application.Contracts.Data;
using Respira.Patient.Domain.Entities;
using Respira.Patient.Domain.Enums;
using Respira.ServiceDefaults.Contracts.CQRS;
using Respira.ServiceDefaults.Contracts.Results;
using Wolverine.Attributes;

namespace Respira.Patient.Application.Features.TreatmentPlans.CreateTreatmentPlan
{
    /*
     * NOTE: this handler should be called by the confirm treatment in clinical
     * service, and shouldn't be public, which means that diagnosis or medicine
     * is already validated in the caller, so we won't validate them by calling
     * to clinical service. Doctor ID also receive from gateway, so we also won't
     * validate as well
     */

    [Middleware(typeof(CreateTreatmentPlanMiddleware))]
    public class CreateTreatmentPlanHandler(IDbContext context, ILogger<CreateTreatmentPlanHandler> logger)
        : ICommandHandler<CreateTreatmentPlanCommand, Result<CreateTreatmentPlanResult>>
    {
        public async Task<Result<CreateTreatmentPlanResult>> HandleAsync(CreateTreatmentPlanCommand command, CancellationToken cancellationToken = default)
        {
            logger.LogInformation("Start upsert treatment plan");

            // Check if patient ID exists
            var patient = await context.Patients
                .FirstOrDefaultAsync(x => x.Id == command.PatientId, cancellationToken);
            if (patient is null)
            {
                logger.LogDebug("Patient not found: {PatientId}", command.PatientId);
                return Result<CreateTreatmentPlanResult>.Failure(new ApplicationError(
                    ApplicationStatus.BadRequest,
                    "Patient not found"));
            }

            if (patient.TreatmentOutcome != TreatmentOutcome.InTreatment)
            {
                logger.LogDebug("Patient is not in treatment anymore: {Detail}", new
                {
                    PatientId = patient.Id,
                    Outcome = patient.TreatmentOutcome
                });
                return Result<CreateTreatmentPlanResult>.Failure(new ApplicationError(
                    ApplicationStatus.BusinessRuleViolation,
                    "Patient treatment already end, cannot create treatment plan anymore"));
            }
            
            // Business rule: can only create a new plan if other plans are all closed
            if (await context.TreatmentPlans.AnyAsync(x => x.PatientId == command.PatientId && x.Status == TreatmentPlanStatus.InProgress, cancellationToken))
            {
                logger.LogDebug("Cannot create a treatment plan: there are still unclosed plan");
                return Result<CreateTreatmentPlanResult>.Failure(new ApplicationError(
                    ApplicationStatus.BusinessRuleViolation,
                    "Cannot create a treatment plan: there are still unclosed plan"));              
            }

            // Get treatment plan by patient ID and diagnosis ID
            var plan = await context.TreatmentPlans
                .Where(x => x.PatientId == command.PatientId && x.DiagnosisId == command.DiagnosisId)
                .FirstOrDefaultAsync(cancellationToken);
            if (plan is null)
            {
                logger.LogDebug("Treatment plan does not exist, created: {Detail}", new
                {
                    command.PatientId,
                    command.DiagnosisId
                });

                // Create treatment plan
                plan = new TreatmentPlan
                {
                    DoctorId = command.DoctorId,
                    PatientId = command.PatientId,
                    DiagnosisId = command.DiagnosisId,
                    Diagnosis = command.Diagnosis,
                    Medicines = command.Medicines,
                    ReasonForMedicineChoice = command.ReasonForMedicineChoice,
                    AdherenceState = command.IsAdhere ? AdherenceState.Adhere : AdherenceState.NotAdhere,
                    Status = TreatmentPlanStatus.InProgress,
                };
                await context.TreatmentPlans.AddAsync(plan, cancellationToken);
            }
            // else
            // {
            //     // If found, check if this is a close case 
            //     if (plan.Status == TreatmentPlanStatus.Closed)
            //     {
            //         logger.LogDebug("Cannot update a treatment plan that was closed");
            //         return Result<CreateTreatmentPlanResult>.Failure(new ApplicationError(
            //             ApplicationStatus.BadRequest,
            //             "Cannot update a treatment plan that was closed"));
            //     }
            //     plan.DoctorId = command.DoctorId;
            //     plan.Diagnosis = command.Diagnosis;
            //     plan.Medicines = command.Medicines;
            //     plan.ReasonForMedicineChoice = command.ReasonForMedicineChoice;
            //     plan.AdherenceState = command.IsAdhere ? AdherenceState.Adhere : AdherenceState.NotAdhere;
            //     plan.Status = TreatmentPlanStatus.InProgress;
            //     plan.UpdatedAt = DateTimeOffset.UtcNow;
            // }

            await context.SaveChangesAsync(cancellationToken);
            return Result<CreateTreatmentPlanResult>.Success(
                ApplicationStatus.Success,
                new CreateTreatmentPlanResult(plan.Id));
        }
    }
}
