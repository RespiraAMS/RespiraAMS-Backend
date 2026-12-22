using Microsoft.EntityFrameworkCore;
using Respira.Clinical.Application.Contracts.Data;
using Respira.Clinical.Application.Features.Diagnosis.GetDiagnosisById;
using Respira.Clinical.Domain.Enums;
using Respira.Clinical.Domain.Models;
using Respira.Clinical.Infrastructure.Data;
using Respira.ServiceDefaults.Contracts.Results;
using DiagnosisEntity = Respira.Clinical.Domain.Entities.Diagnosis;

namespace Respira.Clinical.Application.Test.Features.Diagnosis.GetDiagnosisById
{
    public class GetDiagnosisByIdHandlerTest : IClassFixture<PostgresFixture>, IAsyncLifetime
    {
        private readonly DbContextOptions<ClinicalDbContext> _options;
        private readonly GetDiagnosisByIdHandler _handler;
        private readonly IDbContext _context;

        public GetDiagnosisByIdHandlerTest(PostgresFixture fixture)
        {
            _options = new DbContextOptionsBuilder<ClinicalDbContext>()
                .UseNpgsql(fixture.ConnectionString).Options;
            _context = new ClinicalDbContext(_options);
            _handler = new(_context);
        }

        public async ValueTask DisposeAsync()
        {
            await _context.DisposeAsync();
        }

        public async ValueTask InitializeAsync()
        {
            await _context.Diagnoses
                .ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task GetDiagnosisById_ExistingDiagnosis_ReturnsSnapshot()
        {
            var variableId = Guid.CreateVersion7();
            var pathogenId = Guid.CreateVersion7();
            var antibioticId = Guid.CreateVersion7();
            var protocolId = Guid.CreateVersion7();
            var doctorId = Guid.CreateVersion7();
            var createdAt = new DateTimeOffset(2026, 1, 15, 8, 30, 0, TimeSpan.Zero);

            var evidence = new EvidenceSnapshot
            {
                Source = "CURB-65",
                Formula = "temperature > 38",
                RelatedObservations =
                [
                    new ObservationReferenceSnapshot(
                        new VariableRef(variableId, "TEMP", ClinicalValueType.Numeric),
                        new ClinicalValueSnapshot
                        {
                            ValueType = ClinicalValueType.Numeric,
                            NumericValue = 38.7m,
                        }),
                ],
                EvaluatedValue = new ClinicalValueSnapshot
                {
                    ValueType = ClinicalValueType.Boolean,
                    BooleanValue = true,
                },
            };

            var diagnosis = new DiagnosisEntity
            {
                Id = Guid.CreateVersion7(),
                DoctorId = doctorId,
                CreatedAt = createdAt,
                ClinicalPicture = new ClinicalPictureSnapshot
                {
                    Observations =
                    [
                        new ClinicalObservationSnapshot
                        {
                            Variable = new ClinicalVariableRef(
                                variableId,
                                "TEMP",
                                "Body temperature",
                                ClinicalValueType.Numeric),
                            Value = new ClinicalValueSnapshot
                            {
                                ValueType = ClinicalValueType.Numeric,
                                NumericValue = 38.7m,
                            },
                        },
                    ],
                    Allergy = new AllergySnapshot
                    {
                        Type = AllergyType.Yes,
                        AllergicAntibiotics =
                        [
                            new AntibioticRef(antibioticId, "Amoxicillin", AwareClassification.Access),
                        ],
                        OtherAllergy = null,
                    },
                    SpecialMedicalHistory = ["Type 2 diabetes mellitus"],
                    OtherInfections = [InfectionType.Sepsis],
                    MicrobialSamples =
                    [
                        new MicrobialSampleSnapshot
                        {
                            SampleType = MicrobialSampleType.Sputum,
                            MicCategory = MicCategory.Susceptible,
                            Pathogen = new PathogenRef(pathogenId, "Streptococcus pneumoniae"),
                        },
                    ],
                },
                DiagnosisResult = new DiagnosisResultSnapshot
                {
                    Severity = Severity.Severe,
                    TreatmentSite = TreatmentSite.IntensiveCareUnit,
                    MetricsSeverityDiagnosis =
                    [
                        new MetricSeverityDiagnosisSnapshot
                        {
                            Code = "CURB-65",
                            Kind = MetricDiagnosisKind.Score,
                            Severity = Severity.Severe,
                            TreatmentSite = TreatmentSite.IntensiveCareUnit,
                            Score = 4,
                            Evidences = [evidence],
                        },
                    ],
                    HeavySuspected = [new PathogenRef(pathogenId, "Streptococcus pneumoniae")],
                    WorthSuspected = [new PathogenRef(pathogenId, "Streptococcus pneumoniae")],
                    Evidences = [evidence],
                    MissingVariables =
                    [
                        new ClinicalVariableRef(
                            Guid.CreateVersion7(),
                            "AGE",
                            "Age",
                            ClinicalValueType.Numeric),
                    ],
                    IsPatientPregnantOrInLactationPhase = true,
                    Egfr = 48.5,
                    MicrobialTestResults =
                    [
                        new MicrobialTestResultSnapshot
                        {
                            SampleType = MicrobialSampleType.Sputum,
                            Category = MicCategory.Susceptible,
                            Pathogen = new PathogenRef(pathogenId, "Streptococcus pneumoniae"),
                            Antibiotics =
                            [
                                new AntibioticRef(antibioticId, "Amoxicillin", AwareClassification.Access),
                            ],
                        },
                    ],
                    Protocols =
                    [
                        new TreatmentProtocolSnapshot
                        {
                            Id = protocolId,
                            Severity = Severity.Severe,
                            TreatmentSite = TreatmentSite.Inpatient,
                            Pathogens = [new PathogenRef(pathogenId, "Streptococcus pneumoniae")],
                            Criteria =
                            [
                                new CriterionRef(Guid.CreateVersion7(), "Severe CAP", "temperature > 38"),
                            ],
                            Medicines =
                            [
                                [new AntibioticRef(antibioticId, "Amoxicillin", AwareClassification.Access)],
                            ],
                        },
                    ],
                },
            };

            await using (var seedContext = new ClinicalDbContext(_options))
            {
                seedContext.Diagnoses.Add(diagnosis);
                await seedContext.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var result = await _handler.HandleAsync(
                new GetDiagnosisByIdQuery { Id = diagnosis.Id },
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess());
            Assert.Null(result.Error);
            Assert.Equal(ApplicationStatus.Success, result.StatusCode);
            Assert.NotNull(result.Data);

            var actual = result.Data;
            Assert.Equal(diagnosis.Id, actual.Id);
            Assert.Equal(doctorId, actual.DoctorId);
            Assert.Equal(createdAt, actual.CreatedAt);

            var picture = actual.ClinicalPicture;
            var observation = Assert.Single(picture.Observations);
            Assert.Equal(variableId, observation.Variable.Id);
            Assert.Equal("TEMP", observation.Variable.Code);
            Assert.Equal("Body temperature", observation.Variable.Name);
            Assert.Equal(ClinicalValueType.Numeric, observation.Variable.ValueType);
            Assert.Equal(38.7m, observation.Value.NumericValue);
            Assert.Equal(AllergyType.Yes, picture.Allergy.Type);
            Assert.Equal(antibioticId, Assert.Single(picture.Allergy.AllergicAntibiotics).Id);
            Assert.Equal(["Type 2 diabetes mellitus"], picture.SpecialMedicalHistory);
            Assert.Equal([InfectionType.Sepsis], picture.OtherInfections);
            Assert.Equal(pathogenId, Assert.Single(picture.MicrobialSamples).Pathogen.Id);

            var diagnosisResult = actual.DiagnosisResult;
            Assert.Equal(Severity.Severe, diagnosisResult.Severity);
            Assert.Equal(TreatmentSite.IntensiveCareUnit, diagnosisResult.TreatmentSite);
            var metric = Assert.Single(diagnosisResult.MetricsSeverityDiagnosis);
            Assert.Equal("CURB-65", metric.Code);
            Assert.Equal(MetricDiagnosisKind.Score, metric.Kind);
            Assert.Equal(4, metric.Score);
            Assert.Equal(pathogenId, Assert.Single(diagnosisResult.HeavySuspected).Id);
            Assert.Equal(pathogenId, Assert.Single(diagnosisResult.WorthSuspected).Id);
            var actualEvidence = Assert.Single(diagnosisResult.Evidences);
            Assert.Equal("CURB-65", actualEvidence.Source);
            Assert.Equal(38.7m, Assert.Single(actualEvidence.RelatedObservations).Value?.NumericValue);
            Assert.True(actualEvidence.EvaluatedValue?.BooleanValue);
            Assert.Equal("AGE", Assert.Single(diagnosisResult.MissingVariables).Code);
            Assert.True(diagnosisResult.IsPatientPregnantOrInLactationPhase);
            Assert.Equal(48.5, diagnosisResult.Egfr);
            Assert.Equal(MicCategory.Susceptible,
                Assert.Single(diagnosisResult.MicrobialTestResults).Category);
            var protocol = Assert.Single(diagnosisResult.Protocols);
            Assert.Equal(protocolId, protocol.Id);
            Assert.Equal("Severe CAP", Assert.Single(protocol.Criteria).Name);
            Assert.Equal(antibioticId, Assert.Single(Assert.Single(protocol.Medicines)).Id);
        }

        [Fact]
        public async Task GetDiagnosisById_UnknownDiagnosis_ReturnsNotFound()
        {
            var result = await _handler.HandleAsync(
                new GetDiagnosisByIdQuery { Id = Guid.CreateVersion7() },
                TestContext.Current.CancellationToken);

            Assert.True(result.IsFailure());
            Assert.Null(result.Data);
            Assert.Equal(ApplicationStatus.ResourceNotFound, result.StatusCode);
            Assert.NotNull(result.Error);
            Assert.Equal(ApplicationStatus.ResourceNotFound, result.Error.StatusCode);
        }
    }
}
