using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Respira.Clinical.Application.Contracts.Data;
using Respira.Clinical.Domain.Enums;
using Respira.Clinical.Domain.Models;
using Respira.Clinical.Domain.Services;
using Respira.ServiceDefaults.Contracts.CQRS;
using Respira.ServiceDefaults.Contracts.Results;
using DiagnosisEntity = Respira.Clinical.Domain.Entities.Diagnosis;

namespace Respira.Clinical.Application.Features.Diagnosis.Diagnose
{
    public class DiagnoseHandler(
        IDbContext context,
        IDiagnoseService service,
        ILogger<DiagnoseHandler> logger)
        : IQueryHandler<DiagnoseQuery, Result<DiagnosisEntity>>
    {
        public async Task<Result<DiagnosisEntity>> HandleAsync(DiagnoseQuery query, CancellationToken cancellationToken = default)
        {
            // Get the clinical context for diagnosis
            var clinicalContext = new ClinicalContext
            {
                Variables = await context.ClinicalVariables
                    .AsNoTracking()
                    .ToListAsync(cancellationToken),
                Pathogens = await context.Pathogens
                    .AsNoTracking()
                    .Include(x => x.RiskFactors)
                    .ThenInclude(f => f.Criterion)
                    .ToListAsync(cancellationToken),
                SuspectedCauses = await context.SuspectedCauses
                    .AsNoTracking()
                    .Include(x => x.Pathogen)
                    .ThenInclude(p => p.RiskFactors)
                    .ThenInclude(f => f.Criterion)
                    .ToListAsync(cancellationToken),
                Metrics = await context.ClinicalMetrics
                    .AsNoTracking()
                    .Include(x => x.Rules)
                    .ThenInclude(r => r.Criterion)
                    .Where(x => x.IsApplied)
                    .ToListAsync(cancellationToken),
                Antibiotics = await context.Antibiotics
                    .AsNoTracking()
                    .Include(x => x.AntibioticGroup)
                    .ToListAsync(cancellationToken),
                AntibioticGroups = await context.AntibioticGroups
                    .AsNoTracking()
                    .Include(x => x.Parent)
                    .ToListAsync(cancellationToken),
                Antibiograms = await context.Antibiograms
                    .AsNoTracking()
                    .Include(x => x.Pathogen)
                    .Include(x => x.Antibiotics)
                    .ToListAsync(cancellationToken),
                TreatmentProtocols = await context.TreatmentProtocols
                    .AsNoTracking()
                    .Where(x => x.IsApplied)
                    .Include(x => x.Pathogens)
                    .Include(x => x.Criteria)
                    .Include(x => x.Treatments)
                    .ThenInclude(x => x.Combination)
                    .ThenInclude(x => x.AntibioticGroup)
                    .ToListAsync(cancellationToken),
            };

            // Validate the observations: check if ID exists and value match with variable
            var observations = new List<ClinicalObservation>();
            foreach (var observation in query.Observations)
            {
                if (clinicalContext.Variables.All(x => x.Id != observation.VariableId))
                {
                    logger.LogDebug("Variable {variableId} not found in clinical context", observation.VariableId);
                    return Result<DiagnosisEntity>.Failure(new ApplicationError(ApplicationStatus.BadRequest, "Variable not found"));
                }

                var variable = clinicalContext.Variables.First(x => x.Id == observation.VariableId);
                switch (variable.ValueType)
                {
                    case ClinicalValueType.Boolean:
                        if (!bool.TryParse(observation.Value, out var value))
                        {
                            logger.LogDebug("Receive boolean variable, but value observed is not boolean: {observation}", observation);
                            return Result<DiagnosisEntity>.Failure(new ApplicationError(ApplicationStatus.BadRequest, "Invalid observation value"));
                        }

                        observations.Add(new ClinicalObservation(variable, value));
                        break;
                    case ClinicalValueType.Numeric:
                        if (!decimal.TryParse(observation.Value, CultureInfo.InvariantCulture, out var numericValue))
                        {
                            logger.LogDebug("Receive numeric variable, but value observed is not numeric: {observation}", observation);
                            return Result<DiagnosisEntity>.Failure(new ApplicationError(ApplicationStatus.BadRequest, "Invalid observation value"));
                        }

                        observations.Add(new ClinicalObservation(variable, numericValue));
                        break;
                    case ClinicalValueType.Categorical:
                        if (string.IsNullOrWhiteSpace(observation.Value))
                        {
                            logger.LogDebug("Receive categorical variable, but value observed is empty: {observation}", observation);
                            return Result<DiagnosisEntity>.Failure(new ApplicationError(ApplicationStatus.BadRequest, "Invalid observation value"));
                        }

                        observations.Add(new ClinicalObservation(variable, observation.Value));
                        break;
                }
            }

            // Check if the samples are valid
            var pathogenIds = query.MicrobialSamples.Select(x => x.PathogenId).Distinct().ToList();
            var pathogenDbCount = await context.Pathogens.CountAsync(x => pathogenIds.Contains(x.Id), cancellationToken);
            if (pathogenDbCount != pathogenIds.Count)
            {
                logger.LogDebug("Not all pathogen IDs exists in database: {Detail}", new
                {
                    PathogenDbCount = pathogenDbCount,
                    PathogenProvidedCount = pathogenIds.Count
                });
                return Result<DiagnosisEntity>.Failure(new ApplicationError(ApplicationStatus.BadRequest, "Not all pathogen IDs exists in database"));
            }

            // Validate the allergies list: check if antibiotic IDs exist
            if (!query.Allergy.AllergicAntibioticIds.All(a => clinicalContext.Antibiotics.Select(x => x.Id).Contains(a)))
            {
                logger.LogDebug("Allergies list contains invalid antibiotic IDs");
                return Result<DiagnosisEntity>.Failure(new ApplicationError(ApplicationStatus.BadRequest, "Invalid allergies list, all IDs must be valid antibiotic IDs"));
            }

            // Internal business rule validation of clinical observations
            var validationResult = service.ValidateObservations(clinicalContext, observations);
            if (validationResult.IsFailure())
            {
                logger.LogDebug("Validation failed: {detail}", validationResult.Error);
                return Result<DiagnosisEntity>.Failure(validationResult.Error!);
            }

            // Construct clinical picture
            var picture = new ClinicalPicture
            {
                Observations = observations,
                Allergy = new Allergy
                {
                    Type = query.Allergy.Type,
                    AllergicAntibiotics = query.Allergy.AllergicAntibioticIds.Select(a => clinicalContext.Antibiotics.First(ab => ab.Id == a)),
                    OtherAllergy = query.Allergy.OtherAllergy
                },
                OtherInfections = query.OtherInfections,
                SpecialMedicalHistory = query.SpecialMedicalHistory,
                MicrobialSamples = query.MicrobialSamples.Select(x => new MicrobialSample
                {
                    MicCategory = x.MicCategory,
                    SampleType = x.SampleType,
                    Pathogen = clinicalContext.Pathogens.First(p => p.Id == x.PathogenId)
                })
            };

            // Duplicate the clinical picture into an immutable value snapshot now,
            // before any reference data can change.
            var clinicalPictureSnapshot = new ClinicalPictureSnapshot
            {
                Observations = [.. picture.Observations.Select(o => new ClinicalObservationSnapshot
                {
                    Variable = new ClinicalVariableRef(o.Variable.Id, o.Variable.Code, o.Variable.Name, o.Variable.ValueType),
                    Value = ClinicalValueSnapshot.FromObservation(o),
                })],
                Allergy = new AllergySnapshot
                {
                    Type = picture.Allergy.Type,
                    AllergicAntibiotics = [.. picture.Allergy.AllergicAntibiotics.Select(a =>
                        new AntibioticRef(a.Id, a.Name, a.Classification))],
                    OtherAllergy = picture.Allergy.OtherAllergy,
                },
                SpecialMedicalHistory = [.. picture.SpecialMedicalHistory],
                OtherInfections = [.. picture.OtherInfections],
                MicrobialSamples = [.. picture.MicrobialSamples.Select(s => new MicrobialSampleSnapshot
                {
                    SampleType = s.SampleType,
                    MicCategory = s.MicCategory,
                    Pathogen = new PathogenRef(s.Pathogen.Id, s.Pathogen.Name),
                })],
            };

            // Start severity and infection diagnosis
            logger.LogInformation("Start severity and infection assessment diagnosis");
            var diagnosisResult = service.Diagnose(clinicalContext, observations);
            if (diagnosisResult.IsFailure())
            {
                logger.LogDebug("Severity and infection diagnosis failed: {error}", diagnosisResult.Error);
                return Result<DiagnosisEntity>.Failure(diagnosisResult.Error!);
            }
            var diagnosis = diagnosisResult.Data!;
            logger.LogInformation("Complete severity and infection assessment diagnosis");

            // Start microbial sample test
            logger.LogInformation("Start microbial test");
            var microbialResult = service.GetMicrobiologicalTestResult(clinicalContext, picture.MicrobialSamples);
            if (microbialResult.IsFailure())
            {
                logger.LogDebug("Microbialogical test diagnosis failed: {error}", microbialResult.Error);
                return Result<DiagnosisEntity>.Failure(microbialResult.Error!);
            }
            var microbial = microbialResult.Data!;
            logger.LogInformation("Complete microbial test");

            // Start recommend treatment
            logger.LogInformation("Start recommend treatment protocols");
            var treatmentResult = service.RecommendTreatment(clinicalContext, picture, diagnosis);
            if (treatmentResult.IsFailure())
            {
                logger.LogDebug("Recommend treatment failed: {error}", treatmentResult.Error);
                return Result<DiagnosisEntity>.Failure(treatmentResult.Error!);
            }
            var treatment = treatmentResult.Data!;
            logger.LogInformation("End recommend treatment protocols");

            var diagnosisResultSnapshot = new DiagnosisResultSnapshot
            {
                Severity = diagnosis.Severity,
                TreatmentSite = diagnosis.TreatmentSite,
                MetricsSeverityDiagnosis = [.. diagnosis.MetricsSeverityDiagnosis.Select(MapMetricSeverityDiagnosis)],
                HeavySuspected = [.. diagnosis.HeavySuspected.Select(p => new PathogenRef(p.Id, p.Name))],
                WorthSuspected = [.. diagnosis.WorthSuspected.Select(p => new PathogenRef(p.Id, p.Name))],
                Evidences = [.. diagnosis.Evidences.Select(MapEvidence)],
                MissingVariables = [.. diagnosis.MissingVariables.Select(v =>
                    new ClinicalVariableRef(v.Id, v.Code, v.Name, v.ValueType))],
                IsPatientPregnantOrInLactationPhase = diagnosis.IsPatientPregnantOrInLactationPhase,
                Egfr = diagnosis.Egfr,
                MicrobialTestResults = [.. microbial.Select(x => new MicrobialTestResultSnapshot
                {
                    SampleType = x.MicrobialSampleType,
                    Category = x.MicCategory,
                    Pathogen = new PathogenRef(x.Pathogen.Id, x.Pathogen.Name),
                    Antibiotics = [.. x.Antibiotics.Select(a => new AntibioticRef(a.Id, a.Name, a.Classification))],
                })],
                Protocols = [.. treatment.Select(x => new TreatmentProtocolSnapshot
                {
                    Id = x.Id,
                    Severity = x.Severity,
                    TreatmentSite = x.TreatmentSite,
                    Pathogens = [.. x.Pathogens.Select(p => new PathogenRef(p.Id, p.Name))],
                    Criteria = [.. x.Criteria.Select(c => new CriterionRef(c.Id, c.Name, c.Formula.ToString()!))],
                    Medicines = [.. x.Treatments.Select(t =>
                        (IReadOnlyList<AntibioticRef>)t.Combination
                            .Select(a => new AntibioticRef(a.Id, a.Name, a.Classification))
                            .ToList())],
                })],
            };

            var diagnosisSnapshot = new DiagnosisEntity
            {
                Id = Guid.CreateVersion7(),
                DoctorId = query.DoctorId,
                CreatedAt = DateTimeOffset.UtcNow,
                ClinicalPicture = clinicalPictureSnapshot,
                DiagnosisResult = diagnosisResultSnapshot,
            };

            await context.Diagnoses.AddAsync(diagnosisSnapshot, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            return Result<DiagnosisEntity>.Success(ApplicationStatus.Success, diagnosisSnapshot);
        }

        private static MetricSeverityDiagnosisSnapshot MapMetricSeverityDiagnosis(MetricsSeverityDiagnosis diagnosis)
        {
            return diagnosis switch
            {
                ScoreMetricsSeverityDiagnosis score => new MetricSeverityDiagnosisSnapshot
                {
                    Code = diagnosis.Code,
                    Kind = MetricDiagnosisKind.Score,
                    Severity = diagnosis.Severity,
                    TreatmentSite = diagnosis.TreatmentSite,
                    Score = score.Score,
                    Evidences = [.. diagnosis.Evidences.Select(MapEvidence)],
                },
                MajorMinorMetricsSeverityDiagnosis majorMinor => new MetricSeverityDiagnosisSnapshot
                {
                    Code = diagnosis.Code,
                    Kind = MetricDiagnosisKind.MajorMinor,
                    Severity = diagnosis.Severity,
                    TreatmentSite = diagnosis.TreatmentSite,
                    MajorMatched = majorMinor.MajorMatched,
                    MinorMatched = majorMinor.MinorMatched,
                    Evidences = [.. diagnosis.Evidences.Select(MapEvidence)],
                },
                _ => throw new InvalidOperationException(
                    $"Unsupported metrics severity diagnosis type: {diagnosis.GetType().Name}"),
            };
        }

        private static EvidenceSnapshot MapEvidence(Evidence evidence)
        {
            return new EvidenceSnapshot
            {
                Source = evidence.Source,
                Formula = evidence.Formula,
                RelatedObservations = [.. evidence.RelatedObservations.Select(o =>
                    new ObservationReferenceSnapshot(o.Variable, ClinicalValueSnapshot.FromValue(o.Value)))],
                MissingVariables = [.. evidence.MissingVariables],
                EvaluatedValue = ClinicalValueSnapshot.FromValue(evidence.EvaluatedValue),
                Score = evidence.Score,
                IsMajor = evidence.IsMajor,
            };
        }
    }
}
