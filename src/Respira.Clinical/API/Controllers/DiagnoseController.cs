using System.Security.Claims;
using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Respira.Clinical.API.Dtos;
using Respira.Clinical.Application.Features.Diagnosis.Diagnose;
using Respira.Clinical.Application.Features.Diagnosis.GetDiagnoseForm;
using Respira.Clinical.Application.Features.Diagnosis.GetDiagnosisById;
using Respira.Clinical.Application.Features.Diagnosis.WarnAntibioticCombination;
using Respira.ServiceDefaults.Contracts.Results;
using Wolverine;
using DiagnosisEntity = Respira.Clinical.Domain.Entities.Diagnosis;

namespace Respira.Clinical.API.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/diagnose")]
    [ApiVersion("1.0")]
    public class DiagnoseController(IMessageBus bus, ILogger<DiagnoseController> logger) : ControllerBase
    {
        private Result? TryGetDoctorId(out Guid doctorId)
        {
            doctorId = Guid.Empty;
            var doctorIdRaw = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (doctorIdRaw is null)
            {
                logger.LogDebug("Failed to get doctor ID from claims");
                return Result.Failure(new ApplicationError(ApplicationStatus.Unauthorized, "Unauthorized access"));
            }

            if (!Guid.TryParse(doctorIdRaw, out doctorId))
            {
                logger.LogDebug("Value in X-ID is not valid UUID");
                return Result.Failure(new ApplicationError(ApplicationStatus.Unauthorized, "Unauthorized access"));
            }

            return null;
        }

        [HttpGet]
        [ProducesResponseType<Result<DiagnoseFormResult>>(StatusCodes.Status200OK)]
        [ProducesResponseType<Result>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<Result>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<Result>(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetDiagnosisForm()
        {
            var result = await bus.InvokeAsync<Result<DiagnoseFormResult>>(new GetDiagnoseFormQuery());
            return result.ToApiResponse();
        }

        [HttpGet("{id:guid}")]
        [ProducesResponseType<Result<DiagnosisEntity>>(StatusCodes.Status200OK)]
        [ProducesResponseType<Result>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<Result>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<Result>(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetDiagnosis(Guid id)
        {
            var result = await bus.InvokeAsync<Result<DiagnosisEntity>>(new GetDiagnosisByIdQuery { Id = id });
            return result.ToApiResponse();
        }

        [HttpPost]
        [ProducesResponseType<Result<DiagnosisEntity>>(StatusCodes.Status200OK)]
        [ProducesResponseType<Result>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<Result>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<Result>(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Diagnose([FromBody] DiagnoseQuery req)
        {
            var authError = TryGetDoctorId(out var doctorId);
            if (authError is not null)
            {
                return authError.ToApiResponse();
            }

            req.DoctorId = doctorId;
            var result = await bus.InvokeAsync<Result<DiagnosisEntity>>(req);
            return result.ToApiResponse();
        }

        [HttpPost]
        [ProducesResponseType<Result<WarnAntibioticCombinationResult>>(StatusCodes.Status200OK)]
        [ProducesResponseType<Result>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<Result>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<Result>(StatusCodes.Status500InternalServerError)]
        [Route("warn-antibiotic-combination")]
        public async Task<IActionResult> WarnAntibioticCombination([FromBody] WarnAntibioticCombinationQuery req)
        {
            var result = await bus.InvokeAsync<Result<WarnAntibioticCombinationResult>>(req);
            return result.ToApiResponse();
        }

        [HttpPost]
        [ProducesResponseType<Result>(StatusCodes.Status200OK)]
        [ProducesResponseType<Result>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<Result>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<Result>(StatusCodes.Status500InternalServerError)]
        [Route("confirm-treatment")]
        public async Task<IActionResult> ConfirmTreatment([FromBody] ConfirmTreatmentRequestDto req)
        {
            // Get doctor ID from the claims
            var authError = TryGetDoctorId(out var doctorId);
            if (authError is not null)
            {
                return authError.ToApiResponse();
            }

            var result = await bus.InvokeAsync<Result>(req.ToQuery(doctorId));
            return result.ToApiResponse();
        }
    }
}
