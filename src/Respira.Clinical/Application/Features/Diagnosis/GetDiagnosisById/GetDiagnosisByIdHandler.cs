using Microsoft.EntityFrameworkCore;
using Respira.Clinical.Application.Contracts.Data;
using Respira.ServiceDefaults.Contracts.CQRS;
using Respira.ServiceDefaults.Contracts.Results;
using DiagnosisEntity = Respira.Clinical.Domain.Entities.Diagnosis;

namespace Respira.Clinical.Application.Features.Diagnosis.GetDiagnosisById
{
    public class GetDiagnosisByIdHandler(IDbContext context)
        : IQueryHandler<GetDiagnosisByIdQuery, Result<DiagnosisEntity>>
    {
        public async Task<Result<DiagnosisEntity>> HandleAsync(
            GetDiagnosisByIdQuery query,
            CancellationToken cancellationToken = default)
        {
            var diagnosis = await context.Diagnoses
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == query.Id, cancellationToken);

            return diagnosis is null
                ? Result<DiagnosisEntity>.Failure(
                    new ApplicationError(ApplicationStatus.ResourceNotFound, "Diagnosis not found"))
                : Result<DiagnosisEntity>.Success(ApplicationStatus.Success, diagnosis);
        }
    }
}
