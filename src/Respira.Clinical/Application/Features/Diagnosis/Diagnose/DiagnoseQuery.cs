using System.Text.Json.Serialization;
using Respira.Clinical.Domain.Enums;
using Respira.ServiceDefaults.Contracts.CQRS;

namespace Respira.Clinical.Application.Features.Diagnosis.Diagnose
{
    /// <summary>
    /// Observation query
    /// </summary>
    /// <param name="VariableId">Clinical variable ID</param>
    /// <param name="Value">
    /// Clinical observation value. Since it's a string, make sure that
    /// you pass correct value, or the parsing will fail
    /// </param>
    public record ObservationQuery(Guid VariableId, string Value);

    public record AllergyQuery
    {
        /// <summary>
        /// Type of allergy
        /// </summary>
        public required AllergyType Type { get; set; }

        /// <summary>
        /// The list of antibiotic IDs that patient's allergic to
        /// </summary>
        public IEnumerable<Guid> AllergicAntibioticIds { get; set; } = [];

        /// <summary>
        /// Other allergy, corresponding to <see cref="AllergyType.Unknown"/> or
        /// <see cref="AllergyType.NonRegisteredAntibiotic"/>
        /// </summary>
        public string? OtherAllergy { get; set; }
    }

    public record MicrobialSampleQuery
    {
        /// <summary>
        /// Microbial sample type
        /// </summary>
        public required MicrobialSampleType SampleType { get; set; }

        /// <summary>
        /// MIC category
        /// </summary>
        public required MicCategory MicCategory { get; set; }

        /// <summary>
        /// Pathogen ID
        /// </summary>
        public required Guid PathogenId { get; set; }
    }

    public record DiagnoseQuery : IQuery
    {
        /// <summary>
        /// Doctor performing the diagnosis. Filled by the API controller from the
        /// authenticated identity and never accepted from the request body.
        /// </summary>
        [JsonIgnore]
        public Guid DoctorId { get; set; }

        public required IEnumerable<ObservationQuery> Observations { get; set; }

        /// <summary>
        /// Patient allergy status
        /// </summary>
        public required AllergyQuery Allergy { get; set; }

        /// <summary>
        /// Special medical history that the system does not cover.
        /// This would be used to warn doctor before making final decision,
        /// and audit when revisit treatment
        /// </summary>
        public IEnumerable<string> SpecialMedicalHistory { get; set; } = [];

        /// <summary>
        /// Other active infections, excluding pneumonia.
        /// </summary>
        public IEnumerable<InfectionType> OtherInfections { get; set; } = [];

        /// <summary>
        /// Microbial samples
        /// </summary>
        public IEnumerable<MicrobialSampleQuery> MicrobialSamples { get; set; } = [];
    }
}
