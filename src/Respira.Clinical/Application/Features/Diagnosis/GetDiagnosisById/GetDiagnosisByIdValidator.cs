using FluentValidation;

namespace Respira.Clinical.Application.Features.Diagnosis.GetDiagnosisById;

public class GetDiagnosisByIdValidator : AbstractValidator<GetDiagnosisByIdQuery>
{
    public GetDiagnosisByIdValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Diagnosis Id is required");
    }
}