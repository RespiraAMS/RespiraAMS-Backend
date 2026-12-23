using Microsoft.EntityFrameworkCore;
using Respira.Doctor.Application.Contracts.Data;
using Respira.Doctor.Domain.Entities;
using Respira.ServiceDefaults.Contracts.CQRS;
using Respira.ServiceDefaults.Contracts.Messages.Doctors;
using Respira.ServiceDefaults.Contracts.Results;

namespace Respira.Doctor.Application.Features.Doctors.Queries.GetFullNameByAccountId;

public sealed class GetDoctorFullNameByAccountIdQueryHandler(IDoctorDbContext dbContext)
    : IQueryHandler<GetDoctorFullNameByAccountIdQuery, Result<DoctorFullNameResult>>
{
    public async Task<Result<DoctorFullNameResult>> HandleAsync(
        GetDoctorFullNameByAccountIdQuery query,
        CancellationToken cancellationToken = default
    )
    {
        BaseDoctor? doctor = await dbContext.Doctors.AsNoTracking()
            .FirstOrDefaultAsync(x => x.AccountId == query.AccountId, cancellationToken);
        doctor ??= await dbContext.HeadDepartmentDoctors.AsNoTracking()
            .FirstOrDefaultAsync(x => x.AccountId == query.AccountId, cancellationToken);

        if (doctor is null)
        {
            return Result<DoctorFullNameResult>.Failure(
                new ApplicationError(ApplicationStatus.ResourceNotFound, "Doctor profile not found")
            );
        }

        return Result<DoctorFullNameResult>.Success(
            ApplicationStatus.Success,
            new DoctorFullNameResult { FullName = $"{doctor.LastName} {doctor.FirstName}".Trim() }
        );
    }
}
