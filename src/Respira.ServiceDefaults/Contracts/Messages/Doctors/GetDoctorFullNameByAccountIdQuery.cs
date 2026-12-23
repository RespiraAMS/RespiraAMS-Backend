using Respira.ServiceDefaults.Contracts.CQRS;

namespace Respira.ServiceDefaults.Contracts.Messages.Doctors;

/// <summary>Gets the display name for an authenticated account from its doctor profile.</summary>
public sealed record GetDoctorFullNameByAccountIdQuery : IQuery
{
    public Guid AccountId { get; init; }
}

public sealed record DoctorFullNameResult
{
    public required string FullName { get; init; }
}

/// <summary>Gets display names for multiple doctor accounts in one request.</summary>
public sealed record GetDoctorFullNamesByAccountIdsQuery : IQuery
{
    public IReadOnlyCollection<Guid> AccountIds { get; init; } = [];
}

public sealed record DoctorFullNameItem
{
    public required Guid AccountId { get; init; }
    public required string FullName { get; init; }
}
