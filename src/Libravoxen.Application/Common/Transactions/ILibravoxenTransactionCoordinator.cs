namespace Libravoxen.Application.Common.Transactions;

/// <summary>
/// Coordinates a single host database transaction and transient retry boundary
/// across repositories sharing the scoped <c>LibravoxenDbContext</c>.
/// </summary>
public interface ILibravoxenTransactionCoordinator
{
    bool HasActiveTransaction { get; }

    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action,
        bool useWriteLockIsolation = false,
        CancellationToken cancellationToken = default);

    Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> action,
        bool useWriteLockIsolation = false,
        CancellationToken cancellationToken = default);

    Task ExecuteWithTransientRetryAsync(
        Func<CancellationToken, Task> action,
        Func<CancellationToken, Task>? beforeAttempt = null,
        bool useWriteLockIsolation = false,
        CancellationToken cancellationToken = default);

    Task<T> ExecuteWithTransientRetryAsync<T>(
        Func<CancellationToken, Task<T>> action,
        Func<CancellationToken, Task>? beforeAttempt = null,
        bool useWriteLockIsolation = false,
        CancellationToken cancellationToken = default);
}
