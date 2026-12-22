using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Respira.Clinical.Application.Contracts.Data;
using Respira.ServiceDefaults.Contracts.CQRS;
using Respira.ServiceDefaults.Contracts.Results;
using Wolverine;

/*
 * NOTE: this is NOT an independent feature.
 *
 * This is just an extension of the diagnose feature.
 * Since the flow of diagnose is basically like this:
 * doctor -clinical picture-> server -diagnosis result-> doctor -pick medicines-> server
 * which has need actor response in a middle of the flow,
 * so we need to split the whole flow into separate handlers.
 * The diagnosis result is persisted as an immutable snapshot by the diagnose
 * handler, so this handler only needs its ID and can evaluate adherence from
 * the stored treatment protocols.
 */

namespace Respira.Clinical.Application.Features.Diagnosis.ConfirmTreatment
{
    public class ConfirmTreatmentHandler(
        IDbContext context,
        IMessageBus bus,
        ILogger<ConfirmTreatmentHandler> logger)
        : IQueryHandler<ConfirmTreatmentQuery, Result>
    {
        public async Task<Result> HandleAsync(ConfirmTreatmentQuery query, CancellationToken cancellationToken = default)
        {
            var diagnosis = await context.Diagnoses
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == query.DiagnosisId, cancellationToken);
            if (diagnosis is null)
            {
                logger.LogDebug("Diagnosis not found: {DiagnosisId}", query.DiagnosisId);
                return Result.Failure(new ApplicationError(
                    ApplicationStatus.ResourceNotFound,
                    "Diagnosis not found"));
            }

            // Get and validate antibiotic IDs
            var medicines = await context.Antibiotics
                .Where(x => query.Medicines.Contains(x.Id))
                .ToListAsync(cancellationToken);
            if (medicines.Count != query.Medicines.Count)
            {
                logger.LogDebug("Not all medicine IDs exist in database: {Detail}", new
                {
                    AntibioticDbCount = medicines.Count,
                    AntibioticProvidedCount = query.Medicines.Count
                });
                return Result.Failure(new ApplicationError(ApplicationStatus.BadRequest, "Not all medicine IDs exist in database"));
            }

            // Check if the medicines picked by the doctor adhere to a recommended
            // treatment protocol stored in the diagnosis snapshot.
            var adherence = diagnosis.DiagnosisResult.Protocols
                .SelectMany(p => p.Medicines)
                .Any(combination =>
                    combination.Count == query.Medicines.Count &&
                    combination.All(a => query.Medicines.Contains(a.Id)));
            logger.LogInformation("Is doctor medicine pick adhere to protocol: {Adhere}", adherence);

            // Validate business rule: if not adhere, then a reason must be provided
            if (!adherence && string.IsNullOrWhiteSpace(query.ReasonForMedicineChoice))
            {
                const string msg = "Medicines picked do not adhere to treatment protocol, but no reason was provided";
                logger.LogDebug(msg);
                return Result.Failure(new ApplicationError(ApplicationStatus.BusinessRuleViolation, msg));
            }

            // Create patient's treatment plan
            var result = await bus.InvokeAsync<Result<CreateTreatmentPlanResult>>(new CreateTreatmentPlanCommand
            {
                DoctorId = query.DoctorId,
                PatientId = query.PatientId,
                DiagnosisId = query.DiagnosisId,
                IsAdhere = adherence,
                Medicines = [.. medicines.Select(x => new AntibioticQuery(x.Id, x.Name, x.Classification))],
                ReasonForMedicineChoice = query.ReasonForMedicineChoice
            }, cancellation: cancellationToken);

            if (result.IsFailure())
            {
                logger.LogDebug("Failed to create treatment plan: {Error}", result.Error);
                return Result.Failure(new ApplicationError(
                    result.Error!.StatusCode,
                    $"Failed to create patient's treatment plan: {result.Error!.Description}"));
            }

            return Result.Success(ApplicationStatus.Success);
        }
    }
}
