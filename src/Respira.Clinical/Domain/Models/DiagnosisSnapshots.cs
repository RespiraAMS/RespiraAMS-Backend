using Respira.Clinical.Domain.Entities;
using Respira.Clinical.Domain.Enums;

namespace Respira.Clinical.Domain.Models
{
    /// <summary>
    /// Minimal reference to a clinical variable stored inside a diagnosis snapshot.
    /// The name and code are duplicated at creation time so later changes to the
    /// clinical variable table cannot alter a historical diagnosis.
    /// </summary>
    public record ClinicalVariableRef(Guid Id, string Code, string Name, ClinicalValueType ValueType)
    {
        public static implicit operator ClinicalVariableRef(ClinicalVariable variable)
        {
            return new ClinicalVariableRef(variable.Id, variable.Code, variable.Name, variable.ValueType);
        }
    }

    public record PathogenRef(Guid Id, string Name)
    {
        public static implicit operator PathogenRef(Pathogen pathogen)
        {
            return new PathogenRef(pathogen.Id, pathogen.Name);
        }
    }

    public record AntibioticRef(Guid Id, string Name, AwareClassification Classification)
    {
        public static implicit operator AntibioticRef(Antibiotic antibiotic)
        {
            return new AntibioticRef(antibiotic.Id, antibiotic.Name, antibiotic.Classification);
        }
    }

    public record CriterionRef(Guid Id, string Name, string Formula);

    /// <summary>
    /// Typed snapshot of a clinical value. Using explicit typed fields instead of
    /// <see cref="object"/> keeps stored JSONB payloads stable across deserialization.
    /// </summary>
    public record ClinicalValueSnapshot
    {
        public required ClinicalValueType ValueType { get; init; }
        public decimal? NumericValue { get; init; }
        public bool? BooleanValue { get; init; }
        public string? CategoricalValue { get; init; }

        public static ClinicalValueSnapshot FromObservation(ClinicalObservation observation)
        {
            return observation.Variable.ValueType switch
            {
                ClinicalValueType.Numeric => new ClinicalValueSnapshot
                {
                    ValueType = ClinicalValueType.Numeric,
                    NumericValue = observation.NumericValue,
                },
                ClinicalValueType.Boolean => new ClinicalValueSnapshot
                {
                    ValueType = ClinicalValueType.Boolean,
                    BooleanValue = observation.BooleanValue,
                },
                ClinicalValueType.Categorical => new ClinicalValueSnapshot
                {
                    ValueType = ClinicalValueType.Categorical,
                    CategoricalValue = observation.CategoricalValue,
                },
                _ => throw new InvalidOperationException(
                    $"Unsupported clinical value type: {observation.Variable.ValueType}")
            };
        }

        public static ClinicalValueSnapshot? FromValue(object? value)
        {
            return value switch
            {
                null => null,
                bool booleanValue => new ClinicalValueSnapshot
                {
                    ValueType = ClinicalValueType.Boolean,
                    BooleanValue = booleanValue,
                },
                decimal decimalValue => Numeric(decimalValue),
                int intValue => Numeric(intValue),
                long longValue => Numeric(longValue),
                double doubleValue => Numeric((decimal)doubleValue),
                float floatValue => Numeric((decimal)floatValue),
                string stringValue => new ClinicalValueSnapshot
                {
                    ValueType = ClinicalValueType.Categorical,
                    CategoricalValue = stringValue,
                },
                _ => throw new InvalidOperationException(
                    $"Unsupported clinical value snapshot type: {value.GetType().Name}")
            };
        }

        private static ClinicalValueSnapshot Numeric(decimal value)
        {
            return new ClinicalValueSnapshot
            {
                ValueType = ClinicalValueType.Numeric,
                NumericValue = value,
            };
        }
    }

    public record ClinicalObservationSnapshot
    {
        public required ClinicalVariableRef Variable { get; init; }
        public required ClinicalValueSnapshot Value { get; init; }
    }

    public record AllergySnapshot
    {
        public required AllergyType Type { get; init; }
        public IReadOnlyList<AntibioticRef> AllergicAntibiotics { get; init; } = [];
        public string? OtherAllergy { get; init; }
    }

    public record MicrobialSampleSnapshot
    {
        public required MicrobialSampleType SampleType { get; init; }
        public required MicCategory MicCategory { get; init; }
        public required PathogenRef Pathogen { get; init; }
    }

    public record ClinicalPictureSnapshot
    {
        public IReadOnlyList<ClinicalObservationSnapshot> Observations { get; init; } = [];
        public required AllergySnapshot Allergy { get; init; }
        public IReadOnlyList<string> SpecialMedicalHistory { get; init; } = [];
        public IReadOnlyList<InfectionType> OtherInfections { get; init; } = [];
        public IReadOnlyList<MicrobialSampleSnapshot> MicrobialSamples { get; init; } = [];
    }

    public record ObservationReferenceSnapshot(VariableRef Variable, ClinicalValueSnapshot? Value);

    public record EvidenceSnapshot
    {
        public required string Source { get; init; }
        public required string Formula { get; init; }
        public IReadOnlyList<ObservationReferenceSnapshot> RelatedObservations { get; init; } = [];
        public IReadOnlyList<VariableRef> MissingVariables { get; init; } = [];
        public ClinicalValueSnapshot? EvaluatedValue { get; init; }
        public decimal? Score { get; init; }
        public bool? IsMajor { get; init; }
    }

    public record MetricSeverityDiagnosisSnapshot
    {
        public required string Code { get; init; }
        public required MetricDiagnosisKind Kind { get; init; }
        public required Severity Severity { get; init; }
        public required TreatmentSite TreatmentSite { get; init; }
        public int? Score { get; init; }
        public int? MajorMatched { get; init; }
        public int? MinorMatched { get; init; }
        public IReadOnlyList<EvidenceSnapshot> Evidences { get; init; } = [];
    }

    public record MicrobialTestResultSnapshot
    {
        public required MicrobialSampleType SampleType { get; init; }
        public required MicCategory Category { get; init; }
        public required PathogenRef Pathogen { get; init; }
        public IReadOnlyList<AntibioticRef> Antibiotics { get; init; } = [];
    }

    public record TreatmentProtocolSnapshot
    {
        public required Guid Id { get; init; }
        public required Severity Severity { get; init; }
        public required TreatmentSite TreatmentSite { get; init; }
        public IReadOnlyList<PathogenRef> Pathogens { get; init; } = [];
        public IReadOnlyList<CriterionRef> Criteria { get; init; } = [];
        public IReadOnlyList<IReadOnlyList<AntibioticRef>> Medicines { get; init; } = [];
    }

    public record DiagnosisResultSnapshot
    {
        public required Severity Severity { get; init; }
        public required TreatmentSite TreatmentSite { get; init; }
        public IReadOnlyList<MetricSeverityDiagnosisSnapshot> MetricsSeverityDiagnosis { get; init; } = [];
        public IReadOnlyList<PathogenRef> HeavySuspected { get; init; } = [];
        public IReadOnlyList<PathogenRef> WorthSuspected { get; init; } = [];
        public IReadOnlyList<EvidenceSnapshot> Evidences { get; init; } = [];
        public IReadOnlyList<ClinicalVariableRef> MissingVariables { get; init; } = [];
        public required bool IsPatientPregnantOrInLactationPhase { get; init; }
        public double? Egfr { get; init; }
        public IReadOnlyList<MicrobialTestResultSnapshot> MicrobialTestResults { get; init; } = [];
        public IReadOnlyList<TreatmentProtocolSnapshot> Protocols { get; init; } = [];
    }
}
