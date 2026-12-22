using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Respira.Clinical.Infrastructure.Util.Database
{
    /// <summary>
    /// Shared jsonb mapping for immutable diagnosis snapshot properties.
    /// </summary>
    public static class SnapshotPropertyBuilderExtensions
    {
        private static ValueComparer<TProperty> CreateSnapshotComparer<TProperty>()
            where TProperty : class
        {
            return new ValueComparer<TProperty>(
                (l, r) => (l == null && r == null) ||
                          (l != null && r != null &&
                           DiagnosisSnapshotSerializer.Serialize(l) == DiagnosisSnapshotSerializer.Serialize(r)),
                v => DiagnosisSnapshotSerializer.Serialize(v).GetHashCode(),
                v => v);
        }

        public static PropertyBuilder<TProperty> HasSnapshotConversion<TProperty>(
            this PropertyBuilder<TProperty> property)
            where TProperty : class
        {
            Expression<Func<TProperty, string>> toProvider =
                v => DiagnosisSnapshotSerializer.Serialize(v);
            Expression<Func<string, TProperty>> fromProvider =
                v => DiagnosisSnapshotSerializer.Deserialize<TProperty>(v);

            property
                .HasColumnType("jsonb")
                .HasConversion(toProvider, fromProvider)
                .Metadata.SetValueComparer(CreateSnapshotComparer<TProperty>());

            return property;
        }
    }
}
