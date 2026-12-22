using Microsoft.EntityFrameworkCore;
using Respira.Clinical.Domain.Entities;
using Respira.ServiceDefaults.Models;

namespace Respira.Clinical.Application.Contracts.Data
{
    public interface IDbContext
    {
        DbSet<ClinicalVariable> ClinicalVariables { get; set; }
        DbSet<Criterion> Criteria { get; set; }
        DbSet<Pathogen> Pathogens { get; set; }
        DbSet<RiskFactor> RiskFactors { get; set; }
        DbSet<ClinicalMetric> ClinicalMetrics { get; set; }
        DbSet<MetricRule> MetricRules { get; set; }
        DbSet<SuspectedCause> SuspectedCauses { get; set; }
        DbSet<Antibiotic> Antibiotics { get; set; }
        DbSet<AntibioticGroup> AntibioticGroups { get; set; }
        DbSet<Dosage> Dosages { get; set; }
        DbSet<Treatment> Treatments { get; set; }
        DbSet<TreatmentProtocol> TreatmentProtocols { get; set; }
        DbSet<Antibiogram> Antibiograms { get; set; }
        DbSet<Diagnosis> Diagnoses { get; set; }

        /// <summary>
        /// Save all changes to database
        /// </summary>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The number of records changed</returns>
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Execute all async db operations in transaction
        /// </summary>
        /// <param name="action">An async action that wrap around all database operations</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Task</returns>
        Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default);

        /// <summary>
        /// Execute all db operations in transaction
        /// </summary>
        /// <param name="action">An action that wrap around all database operations</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Task</returns>
        Task ExecuteInTransactionAsync(Action action, CancellationToken cancellationToken = default);

        /// <summary>
        /// Stubs are ONLY used to establish join-table FKs, without the need to fetch the actual data from database
        /// </summary>
        /// <param name="id">ID of the item that get attached</param>
        /// <typeparam name="T">Type of the item that get attached</typeparam>
        /// <returns>The object of type T</returns>
        T AttachStub<T>(Guid id) where T : Base;

        /// <summary>
        /// Helper method: used to bypass change tracking of EF Core when updating (adding) a list of IDs
        /// to an entity (which basically adding new records in the join table)
        /// </summary>
        /// <param name="collection">The collection of the item to be added</param>
        /// <param name="ids">The list of IDs to be added</param>
        /// <typeparam name="T">Type of the item</typeparam>
        void UpdateRelations<T>(ICollection<T> collection, IEnumerable<Guid>? ids) where T : Base;

        /// <summary>
        /// Dispose the context
        /// </summary>
        ValueTask DisposeAsync();
    }
}
