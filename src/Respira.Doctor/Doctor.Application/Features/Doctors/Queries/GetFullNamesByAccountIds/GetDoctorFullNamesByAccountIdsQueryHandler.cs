using Microsoft.EntityFrameworkCore;
using Respira.Doctor.Application.Contracts.Data;
using Respira.ServiceDefaults.Contracts.CQRS;
using Respira.ServiceDefaults.Contracts.Messages.Doctors;
using Respira.ServiceDefaults.Contracts.Results;

namespace Respira.Doctor.Application.Features.Doctors.Queries.GetFullNamesByAccountIds;

public sealed class GetDoctorFullNamesByAccountIdsQueryHandler(IDoctorDbContext dbContext)
    : IQueryHandler<GetDoctorFullNamesByAccountIdsQuery, Result<List<DoctorFullNameItem>>>
{
    public async Task<Result<List<DoctorFullNameItem>>> HandleAsync(
        GetDoctorFullNamesByAccountIdsQuery query,
        CancellationToken cancellationToken = default
    )
    {
        var accountIds = query.AccountIds.Distinct().ToArray();
        var doctors = await dbContext.Doctors.AsNoTracking()
            .Where(x => accountIds.Contains(x.AccountId))
            .Select(x => new { x.AccountId, x.FirstName, x.LastName })
            .ToListAsync(cancellationToken);
        var headDoctors = await dbContext.HeadDepartmentDoctors.AsNoTracking()
            .Where(x => accountIds.Contains(x.AccountId))
            .Select(x => new { x.AccountId, x.FirstName, x.LastName })
            .ToListAsync(cancellationToken);

        var result = doctors.Concat(headDoctors)
            .Select(x => new DoctorFullNameItem
            {
                AccountId = x.AccountId,
                FullName = $"{x.LastName} {x.FirstName}".Trim(),
            })
            .ToList();

        return Result<List<DoctorFullNameItem>>.Success(ApplicationStatus.Success, result);
    }
}
