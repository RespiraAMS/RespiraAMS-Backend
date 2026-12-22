using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Respira.Clinical.Application.Contracts.Data;
using Respira.Clinical.Application.Features.Diagnosis.ConfirmTreatment;
using Respira.Clinical.Domain.Entities;
using Respira.Clinical.Domain.Enums;
using Respira.Clinical.Domain.Models;
using Respira.Clinical.Infrastructure.Data;
using Respira.ServiceDefaults.Contracts.Results;
using Wolverine;
using DiagnosisEntity = Respira.Clinical.Domain.Entities.Diagnosis;

namespace Respira.Clinical.Application.Test.Features.Diagnosis.ConfirmTreatment
{
    public class ConfirmTreatmentHandlerTest : IClassFixture<PostgresFixture>, IAsyncLifetime
    {
        private readonly DbContextOptions<ClinicalDbContext> _options;
        private readonly ConfirmTreatmentHandler _handler;
        private readonly IDbContext _context;
        private readonly Mock<IMessageBus> _bus;

        public ConfirmTreatmentHandlerTest(PostgresFixture fixture)
        {
            // Create handler dependencies
            _options = new DbContextOptionsBuilder<ClinicalDbContext>()
                .UseNpgsql(fixture.ConnectionString).Options;
            _context = new ClinicalDbContext(_options);
            // Strict so an unexpected message on the bus (wrong id, wrong order) fails
            _bus = new Mock<IMessageBus>(MockBehavior.Strict);
            var logger = new Mock<ILogger<ConfirmTreatmentHandler>>().Object;

            // Initialize handler
            _handler = new(_context, _bus.Object, logger);
        }

        public async ValueTask DisposeAsync()
        {
            await _context.DisposeAsync();
        }

        public async ValueTask InitializeAsync()
        {
            // Clear leftover data (children first for FK constraints). IgnoreQueryFilters
            // is needed because soft deleted rows are hidden by the query filter but
            // still occupy the table
            await _context.Diagnoses
                .ExecuteDeleteAsync(TestContext.Current.CancellationToken);
            await _context.Antibiotics.IgnoreQueryFilters()
                .ExecuteDeleteAsync(TestContext.Current.CancellationToken);
            // A group can reference its parent, so delete sub-groups before parents
            await _context.AntibioticGroups.IgnoreQueryFilters()
                .Where(x => x.ParentId != null)
                .ExecuteDeleteAsync(TestContext.Current.CancellationToken);
            await _context.AntibioticGroups.IgnoreQueryFilters()
                .ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        }

        #region Seed helpers

        private sealed record SeedData(
            AntibioticGroup BetaLactams,
            AntibioticGroup Cephalosporins,
            AntibioticGroup Carbapenems,
            AntibioticGroup Macrolides,
            AntibioticGroup Fluoroquinolones,
            AntibioticGroup Glycopeptides,
            Antibiotic Amoxicillin,
            Antibiotic Ampicillin,
            Antibiotic Ceftriaxone,
            Antibiotic Meropenem,
            Antibiotic Azithromycin,
            Antibiotic Levofloxacin,
            Antibiotic Vancomycin,
            Antibiotic RetiredAntibiotic);

        private static AntibioticGroup Group(string name, Guid? parentId = null)
        {
            return new AntibioticGroup
            {
                Name = name,
                Description = $"{name} antibiotic group",
                ParentId = parentId,
            };
        }

        private static Antibiotic Antibiotic(
            string name,
            Guid groupId,
            AwareClassification classification,
            bool softDeleted = false)
        {
            return new Antibiotic
            {
                Name = name,
                AntibioticGroupId = groupId,
                Classification = classification,
                IsDeleted = softDeleted,
                DeletedAt = softDeleted ? DateTimeOffset.UtcNow : null,
            };
        }

        /*
         * Seeds a realistic antibiotic catalogue with a two-level group hierarchy
         * (beta-lactams branch into cephalosporins and carbapenems), so both the
         * "same group" and the "common ancestor" business rules can be exercised.
         */
        private async Task<SeedData> SeedAsync()
        {
            var betaLactams = Group("Beta-lactams");
            var cephalosporins = Group("Cephalosporins", betaLactams.Id);
            var carbapenems = Group("Carbapenems", betaLactams.Id);
            var macrolides = Group("Macrolides");
            var fluoroquinolones = Group("Fluoroquinolones");
            var glycopeptides = Group("Glycopeptides");

            var amoxicillin = Antibiotic("Amoxicillin", betaLactams.Id, AwareClassification.Access);
            var ampicillin = Antibiotic("Ampicillin", betaLactams.Id, AwareClassification.Access);
            var ceftriaxone = Antibiotic("Ceftriaxone", cephalosporins.Id, AwareClassification.Watch);
            var meropenem = Antibiotic("Meropenem", carbapenems.Id, AwareClassification.Reserve);
            var azithromycin = Antibiotic("Azithromycin", macrolides.Id, AwareClassification.Watch);
            var levofloxacin = Antibiotic("Levofloxacin", fluoroquinolones.Id, AwareClassification.Watch);
            var vancomycin = Antibiotic("Vancomycin", glycopeptides.Id, AwareClassification.Watch);
            var telavancin = Antibiotic(
                "Telavancin", glycopeptides.Id, AwareClassification.Watch, softDeleted: true);

            await using var seedContext = new ClinicalDbContext(_options);
            seedContext.AntibioticGroups.AddRange(
                betaLactams,
                cephalosporins,
                carbapenems,
                macrolides,
                fluoroquinolones,
                glycopeptides);
            seedContext.Antibiotics.AddRange(
                amoxicillin,
                ampicillin,
                ceftriaxone,
                meropenem,
                azithromycin,
                levofloxacin,
                vancomycin,
                telavancin);
            await seedContext.SaveChangesAsync(TestContext.Current.CancellationToken);

            return new SeedData(
                betaLactams,
                cephalosporins,
                carbapenems,
                macrolides,
                fluoroquinolones,
                glycopeptides,
                amoxicillin,
                ampicillin,
                ceftriaxone,
                meropenem,
                azithromycin,
                levofloxacin,
                vancomycin,
                telavancin);
        }

        #endregion

        #region Query and diagnosis helpers

        private static ConfirmTreatmentQuery CreateQuery(
            Guid diagnosisId,
            List<Guid> medicines,
            string? reason = null,
            Guid? doctorId = null,
            Guid? patientId = null)
        {
            return new ConfirmTreatmentQuery
            {
                DoctorId = doctorId ?? Guid.CreateVersion7(),
                PatientId = patientId ?? Guid.CreateVersion7(),
                DiagnosisId = diagnosisId,
                Medicines = medicines,
                ReasonForMedicineChoice = reason,
            };
        }

        /*
         * Persists a diagnosis snapshot with a single treatment protocol containing
         * the given medicine combinations, mirroring what the diagnose handler stores.
         */
        private async Task<DiagnosisEntity> SeedDiagnosisAsync(
            Guid? diagnosisId = null,
            params Guid[][] combinations)
        {
            return await SeedDiagnosisWithProtocolsAsync(diagnosisId, [combinations]);
        }

        private async Task<DiagnosisEntity> SeedDiagnosisWithProtocolsAsync(
            Guid? diagnosisId = null,
            params Guid[][][] protocolCombinations)
        {
            var protocols = protocolCombinations
                .Select(combinations => new TreatmentProtocolSnapshot
                {
                    Id = Guid.CreateVersion7(),
                    Severity = Severity.Severe,
                    TreatmentSite = TreatmentSite.Inpatient,
                    Medicines = combinations
                        .Select(combination => (IReadOnlyList<AntibioticRef>)combination
                            .Select(id => new AntibioticRef(id, "Antibiotic", AwareClassification.Watch))
                            .ToList())
                        .ToList(),
                })
                .ToList();

            var diagnosis = new DiagnosisEntity
            {
                Id = diagnosisId ?? Guid.CreateVersion7(),
                DoctorId = Guid.CreateVersion7(),
                CreatedAt = DateTimeOffset.UtcNow,
                ClinicalPicture = new ClinicalPictureSnapshot
                {
                    Allergy = new AllergySnapshot { Type = AllergyType.No },
                },
                DiagnosisResult = new DiagnosisResultSnapshot
                {
                    Severity = Severity.Severe,
                    TreatmentSite = TreatmentSite.Inpatient,
                    IsPatientPregnantOrInLactationPhase = false,
                    Protocols = protocols,
                },
            };

            await using var seedContext = new ClinicalDbContext(_options);
            seedContext.Diagnoses.Add(diagnosis);
            await seedContext.SaveChangesAsync(TestContext.Current.CancellationToken);
            return diagnosis;
        }

        #endregion

        #region Bus helpers

        private void SetupBusSuccess(Action<CreateTreatmentPlanCommand>? capture = null)
        {
            _bus
                .Setup(x => x.InvokeAsync<Result<CreateTreatmentPlanResult>>(
                    It.IsAny<object>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<TimeSpan?>()))
                .Returns<object, CancellationToken, TimeSpan?>((message, _, _) =>
                {
                    capture?.Invoke(Assert.IsType<CreateTreatmentPlanCommand>(message));
                    return Task.FromResult(
                        Result<CreateTreatmentPlanResult>.Success(
                            ApplicationStatus.Success,
                            new CreateTreatmentPlanResult(Guid.CreateVersion7())));
                });
        }

        private void SetupBusFailure(ApplicationError error)
        {
            _bus
                .Setup(x => x.InvokeAsync<Result<CreateTreatmentPlanResult>>(
                    It.IsAny<object>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<TimeSpan?>()))
                .Returns<object, CancellationToken, TimeSpan?>((_, _, _) =>
                    Task.FromResult(
                        Result<CreateTreatmentPlanResult>.Failure(error)));
        }

        private void VerifyBusInvokedOnce()
        {
            _bus.Verify(x => x.InvokeAsync<Result<CreateTreatmentPlanResult>>(
                It.IsAny<object>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<TimeSpan?>()), Times.Once);
        }

        private void VerifyBusNotInvoked()
        {
            _bus.Verify(x => x.InvokeAsync<Result<CreateTreatmentPlanResult>>(
                It.IsAny<object>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<TimeSpan?>()), Times.Never);
        }

        private static void AssertFailure(Result result, string expectedStatusCode)
        {
            Assert.True(result.IsFailure());
            Assert.Equal(expectedStatusCode, result.StatusCode);
            Assert.NotNull(result.Error);
            Assert.Equal(expectedStatusCode, result.Error.StatusCode);
        }

        #endregion

        #region Happy path

        [Fact]
        public async Task ConfirmTreatment_AdherentCombination_ForwardsTreatmentPlan_Success()
        {
            var seed = await SeedAsync();
            var doctorId = Guid.CreateVersion7();
            var patientId = Guid.CreateVersion7();

            // Conventional moderate CAP therapy: 3rd generation cephalosporin + macrolide
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);

            CreateTreatmentPlanCommand? captured = null;
            SetupBusSuccess(command => captured = command);

            var query = CreateQuery(
                diagnosis.Id,
                [seed.Ceftriaxone.Id, seed.Azithromycin.Id],
                doctorId: doctorId,
                patientId: patientId);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess());
            Assert.Null(result.Error);
            Assert.Equal(ApplicationStatus.Success, result.StatusCode);

            Assert.NotNull(captured);
            Assert.Equal(doctorId, captured.DoctorId);
            Assert.Equal(patientId, captured.PatientId);
            Assert.Equal(diagnosis.Id, captured.DiagnosisId);
            // The pick matches a protocol combination exactly, so no reason is needed
            Assert.True(captured.IsAdhere);
            Assert.Null(captured.ReasonForMedicineChoice);

            // The medicine catalogue data is resolved from the database
            Assert.Equal(2, captured.Medicines.Count);
            var ceftriaxone = Assert.Single(
                captured.Medicines, x => x.Id == seed.Ceftriaxone.Id);
            Assert.Equal("Ceftriaxone", ceftriaxone.Name);
            Assert.Equal(AwareClassification.Watch, ceftriaxone.Classification);
            var azithromycin = Assert.Single(
                captured.Medicines, x => x.Id == seed.Azithromycin.Id);
            Assert.Equal("Azithromycin", azithromycin.Name);
            Assert.Equal(AwareClassification.Watch, azithromycin.Classification);

            VerifyBusInvokedOnce();
        }

        [Fact]
        public async Task ConfirmTreatment_SingleMedicineCombination_Success()
        {
            // Boundary: 1 medicine is the smallest possible protocol combination
            // (a single antibiotic never shares a group with itself)
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Levofloxacin.Id]);

            CreateTreatmentPlanCommand? captured = null;
            SetupBusSuccess(command => captured = command);

            var query = CreateQuery(diagnosis.Id, [seed.Levofloxacin.Id]);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess());
            Assert.NotNull(captured);
            Assert.True(captured.IsAdhere);
            Assert.Equal([seed.Levofloxacin.Id], captured.Medicines.Select(x => x.Id));

            VerifyBusInvokedOnce();
        }

        [Fact]
        public async Task ConfirmTreatment_AdherentCombinationInDifferentOrder_Success()
        {
            // Adherence is a set comparison: the order the doctor picked the medicines
            // does not matter
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);

            CreateTreatmentPlanCommand? captured = null;
            SetupBusSuccess(command => captured = command);

            var query = CreateQuery(
                diagnosis.Id, [seed.Azithromycin.Id, seed.Ceftriaxone.Id]);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess());
            Assert.NotNull(captured);
            Assert.True(captured.IsAdhere);
            Assert.Null(captured.ReasonForMedicineChoice);
            Assert.Equal(
                new[] { seed.Ceftriaxone.Id, seed.Azithromycin.Id }.OrderBy(x => x.ToString()),
                captured.Medicines.Select(x => x.Id).OrderBy(x => x.ToString()));

            VerifyBusInvokedOnce();
        }

        [Fact]
        public async Task ConfirmTreatment_AdherentCombinationInLaterProtocol_Success()
        {
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisWithProtocolsAsync(
                protocolCombinations:
                [
                    [[seed.Levofloxacin.Id]],
                    [[seed.Ceftriaxone.Id, seed.Azithromycin.Id]],
                ]);

            CreateTreatmentPlanCommand? captured = null;
            SetupBusSuccess(command => captured = command);

            var query = CreateQuery(
                diagnosis.Id, [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess());
            Assert.NotNull(captured);
            Assert.True(captured.IsAdhere);

            VerifyBusInvokedOnce();
        }

        [Fact]
        public async Task ConfirmTreatment_AdherentCombinationWithReason_Success()
        {
            // A reason is optional when the pick adheres to a protocol
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);

            CreateTreatmentPlanCommand? captured = null;
            SetupBusSuccess(command => captured = command);

            const string reason = "Renal dosing adjusted for eGFR 48.5 mL/min/1.73m2";
            var query = CreateQuery(
                diagnosis.Id,
                [seed.Ceftriaxone.Id, seed.Azithromycin.Id],
                reason);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess());
            Assert.NotNull(captured);
            Assert.True(captured.IsAdhere);
            Assert.Equal(reason, captured.ReasonForMedicineChoice);

            VerifyBusInvokedOnce();
        }

        [Fact]
        public async Task ConfirmTreatment_NonAdherentWithReason_Success()
        {
            var seed = await SeedAsync();
            // Protocol recommends cephalosporin + macrolide, but the doctor picks
            // a carbapenem + glycopeptide (unrelated group lineages, so the
            // combination itself is valid)
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);

            CreateTreatmentPlanCommand? captured = null;
            SetupBusSuccess(command => captured = command);

            const string reason =
                "Blood culture grew Pseudomonas aeruginosa; escalated to meropenem and added vancomycin for suspected MRSA";
            var query = CreateQuery(
                diagnosis.Id, [seed.Meropenem.Id, seed.Vancomycin.Id], reason);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess());
            Assert.NotNull(captured);
            Assert.False(captured.IsAdhere);
            Assert.Equal(reason, captured.ReasonForMedicineChoice);
            Assert.Equal(
                new[] { seed.Meropenem.Id, seed.Vancomycin.Id }.OrderBy(x => x.ToString()),
                captured.Medicines.Select(x => x.Id).OrderBy(x => x.ToString()));

            VerifyBusInvokedOnce();
        }

        [Fact]
        public async Task ConfirmTreatment_DiagnosisWithoutProtocolsWithReason_Success()
        {
            // Boundary: 0 recommended protocols means any pick is non-adherent,
            // which is allowed as long as a reason is supplied
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisWithProtocolsAsync();

            CreateTreatmentPlanCommand? captured = null;
            SetupBusSuccess(command => captured = command);

            var query = CreateQuery(
                diagnosis.Id,
                [seed.Levofloxacin.Id],
                "No protocol matched the patient's severity and treatment site");

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess());
            Assert.NotNull(captured);
            Assert.Equal(diagnosis.Id, captured.DiagnosisId);
            Assert.False(captured.IsAdhere);
            Assert.Equal(
                "No protocol matched the patient's severity and treatment site",
                captured.ReasonForMedicineChoice);

            VerifyBusInvokedOnce();
        }

        [Fact]
        public async Task ConfirmTreatment_ProtocolWithEmptyCombinationWithReason_Success()
        {
            // Boundary: an empty combination has 0 medicines, while the doctor
            // picked 1, so it cannot count as adherent
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(combinations: []);

            CreateTreatmentPlanCommand? captured = null;
            SetupBusSuccess(command => captured = command);

            var query = CreateQuery(
                diagnosis.Id,
                [seed.Levofloxacin.Id],
                "Recommended protocol had no medicine combination available");

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess());
            Assert.NotNull(captured);
            Assert.False(captured.IsAdhere);

            VerifyBusInvokedOnce();
        }

        #endregion

        #region Fail path

        [Fact]
        public async Task ConfirmTreatment_UnknownDiagnosis_Fails()
        {
            var seed = await SeedAsync();
            var query = CreateQuery(
                Guid.CreateVersion7(), [seed.Levofloxacin.Id]);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            AssertFailure(result, ApplicationStatus.ResourceNotFound);
            VerifyBusNotInvoked();
        }

        [Fact]
        public async Task ConfirmTreatment_UnknownMedicine_Fails()
        {
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Levofloxacin.Id]);
            // Boundary: 1 of the 2 provided IDs does not exist in the catalogue
            var query = CreateQuery(
                diagnosis.Id, [seed.Levofloxacin.Id, Guid.CreateVersion7()]);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            AssertFailure(result, ApplicationStatus.BadRequest);
            VerifyBusNotInvoked();
        }

        [Fact]
        public async Task ConfirmTreatment_RetiredMedicine_Fails()
        {
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.RetiredAntibiotic.Id]);
            // The medicine still exists in the table, but it is soft deleted and
            // therefore must not be prescribable anymore
            var query = CreateQuery(
                diagnosis.Id, [seed.RetiredAntibiotic.Id], "Legacy protocol");

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            AssertFailure(result, ApplicationStatus.BadRequest);
            VerifyBusNotInvoked();
        }

        [Fact]
        public async Task ConfirmTreatment_DuplicateMedicine_Fails()
        {
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Levofloxacin.Id]);
            // Boundary: 2 provided entries resolve to 1 catalogue medicine
            var query = CreateQuery(
                diagnosis.Id, [seed.Levofloxacin.Id, seed.Levofloxacin.Id], "Duplicate");

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            AssertFailure(result, ApplicationStatus.BadRequest);
            VerifyBusNotInvoked();
        }

        [Fact]
        public async Task ConfirmTreatment_NonAdherentWithoutReason_Fails()
        {
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);
            // Different protocol pick with no justification
            var query = CreateQuery(
                diagnosis.Id, [seed.Meropenem.Id, seed.Vancomycin.Id], reason: null);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            AssertFailure(result, ApplicationStatus.BusinessRuleViolation);
            VerifyBusNotInvoked();
        }

        // Boundary: a reason consisting only of whitespace is treated as missing
        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("   ")]
        [InlineData("\t")]
        [InlineData("\n")]
        public async Task ConfirmTreatment_NonAdherentWithBlankReason_Fails(string reason)
        {
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);
            var query = CreateQuery(
                diagnosis.Id, [seed.Meropenem.Id, seed.Vancomycin.Id], reason);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            AssertFailure(result, ApplicationStatus.BusinessRuleViolation);
            VerifyBusNotInvoked();
        }

        [Fact]
        public async Task ConfirmTreatment_SameCountButDifferentMedicineWithoutReason_Fails()
        {
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);
            // Boundary: same number of medicines as the protocol, but one ID differs,
            // so the pick is not adherent
            var query = CreateQuery(
                diagnosis.Id, [seed.Ceftriaxone.Id, seed.Levofloxacin.Id], reason: null);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            AssertFailure(result, ApplicationStatus.BusinessRuleViolation);
            VerifyBusNotInvoked();
        }

        [Fact]
        public async Task ConfirmTreatment_SubsetOfProtocolCombinationWithoutReason_Fails()
        {
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);
            // Boundary: one medicine fewer than the protocol combination
            var query = CreateQuery(
                diagnosis.Id, [seed.Ceftriaxone.Id], reason: null);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            AssertFailure(result, ApplicationStatus.BusinessRuleViolation);
            VerifyBusNotInvoked();
        }

        [Fact]
        public async Task ConfirmTreatment_SupersetOfProtocolCombinationWithoutReason_Fails()
        {
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);
            // Boundary: one medicine more than the protocol combination. All three
            // belong to different lineages, so only adherence is violated
            var query = CreateQuery(
                diagnosis.Id,
                [seed.Ceftriaxone.Id, seed.Azithromycin.Id, seed.Levofloxacin.Id],
                reason: null);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            AssertFailure(result, ApplicationStatus.BusinessRuleViolation);
            VerifyBusNotInvoked();
        }

        // The upstream error must be passed back with its original status code
        [Theory]
        [InlineData(ApplicationStatus.ResourceNotFound)]
        [InlineData(ApplicationStatus.BusinessRuleViolation)]
        [InlineData(ApplicationStatus.ServerError)]
        [InlineData(ApplicationStatus.Timeout)]
        public async Task ConfirmTreatment_TreatmentPlanCreationFails_PropagatesError(
            string upstreamStatusCode)
        {
            var seed = await SeedAsync();
            var diagnosis = await SeedDiagnosisAsync(
                combinations: [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);

            var upstreamError = new ApplicationError(
                upstreamStatusCode,
                "The patient service could not persist the treatment plan");
            SetupBusFailure(upstreamError);

            var query = CreateQuery(
                diagnosis.Id, [seed.Ceftriaxone.Id, seed.Azithromycin.Id]);

            var result = await _handler.HandleAsync(
                query, TestContext.Current.CancellationToken);

            AssertFailure(result, upstreamStatusCode);
            Assert.Contains(upstreamError.Description, result.Error!.Description);

            VerifyBusInvokedOnce();
        }

        #endregion
    }
}
