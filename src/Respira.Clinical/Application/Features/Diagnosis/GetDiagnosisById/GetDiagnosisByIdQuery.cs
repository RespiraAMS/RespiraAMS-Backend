using Respira.ServiceDefaults.Contracts.CQRS;

namespace Respira.Clinical.Application.Features.Diagnosis.GetDiagnosisById
{
    public record GetDiagnosisByIdQuery : IQuery
    {
        public required Guid Id { get; set; }
    }
}
