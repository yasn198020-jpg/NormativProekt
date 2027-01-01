namespace NormativProekt.Core.Contracts;

/// <summary>
/// Read-only access to domain entities. Implementations belong to platform infrastructure.
/// </summary>
public interface IReadOnlyRepository<T> where T : class
{
    ValueTask<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    IAsyncEnumerable<T> GetAllAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Append-only persistence for immutable historical records.
/// </summary>
public interface IAppendOnlyRepository<T> : IReadOnlyRepository<T> where T : class
{
    ValueTask AddAsync(T entity, CancellationToken cancellationToken = default);
}

/// <summary>
/// Persistence contract without physical deletion, preserving historical references.
/// </summary>
public interface IRepository<T> : IReadOnlyRepository<T> where T : class
{
    ValueTask AddAsync(T entity, CancellationToken cancellationToken = default);

    ValueTask UpdateAsync(T entity, CancellationToken cancellationToken = default);
}

/// <summary>
/// Groups persistence changes into one infrastructure-managed transaction.
/// </summary>
public interface IUnitOfWork
{
    ValueTask<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
