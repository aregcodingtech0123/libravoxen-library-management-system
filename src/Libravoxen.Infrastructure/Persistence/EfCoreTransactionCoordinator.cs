using System.Data;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Transactions;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Libravoxen.Infrastructure.Persistence;

public sealed class EfCoreTransactionCoordinator(LibravoxenDbContext dbContext)
    : ILibravoxenTransactionCoordinator
{
    public const int MaxTransientRetries = 5;

    public bool HasActiveTransaction => dbContext.Database.CurrentTransaction is not null;

    public Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action,
        bool useWriteLockIsolation = false,
        CancellationToken cancellationToken = default) =>
        ExecuteInTransactionAsync<object?>(
            async ct =>
            {
                await action(ct);
                return null;
            },
            useWriteLockIsolation,
            cancellationToken);

    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> action,
        bool useWriteLockIsolation = false,
        CancellationToken cancellationToken = default)
    {
        if (HasActiveTransaction)
        {
            return await action(cancellationToken);
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await BeginHostTransactionAsync(useWriteLockIsolation, cancellationToken);
            try
            {
                var result = await action(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return result;
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                dbContext.ChangeTracker.Clear();
                throw;
            }
        });
    }

    public Task ExecuteWithTransientRetryAsync(
        Func<CancellationToken, Task> action,
        Func<CancellationToken, Task>? beforeAttempt = null,
        bool useWriteLockIsolation = false,
        CancellationToken cancellationToken = default) =>
        ExecuteWithTransientRetryAsync<object?>(
            async ct =>
            {
                await action(ct);
                return null;
            },
            beforeAttempt,
            useWriteLockIsolation,
            cancellationToken);

    public async Task<T> ExecuteWithTransientRetryAsync<T>(
        Func<CancellationToken, Task<T>> action,
        Func<CancellationToken, Task>? beforeAttempt = null,
        bool useWriteLockIsolation = false,
        CancellationToken cancellationToken = default)
    {
        if (HasActiveTransaction)
        {
            return await action(cancellationToken);
        }

        Exception? lastTransient = null;

        for (var attempt = 1; attempt <= MaxTransientRetries; attempt++)
        {
            if (beforeAttempt is not null)
            {
                await beforeAttempt(cancellationToken);
            }

            try
            {
                dbContext.ChangeTracker.Clear();
                return await ExecuteInTransactionAsync(action, useWriteLockIsolation, cancellationToken);
            }
            catch (Exception ex) when (IsTransientRetryable(ex) && attempt < MaxTransientRetries)
            {
                lastTransient = ex;
                dbContext.ChangeTracker.Clear();
                await Task.Delay(TimeSpan.FromMilliseconds(25 * attempt), cancellationToken);
            }
            catch (Exception ex) when (IsTransientRetryable(ex))
            {
                lastTransient = ex;
                dbContext.ChangeTracker.Clear();
                break;
            }
        }

        throw new TransientPersistenceException(
            "Could not complete the operation due to transient database contention.",
            lastTransient!);
    }

    private async Task<IDbContextTransaction> BeginHostTransactionAsync(
        bool useWriteLockIsolation,
        CancellationToken cancellationToken)
    {
        if (useWriteLockIsolation && dbContext.Database.IsSqlite())
        {
            var connection = (SqliteConnection)dbContext.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            var sqliteTransaction = (SqliteTransaction)await connection.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);
            return await dbContext.Database.UseTransactionAsync(sqliteTransaction, cancellationToken)
                ?? throw new InvalidOperationException("Could not attach the SQLite host transaction.");
        }

        return await dbContext.Database.BeginTransactionAsync(cancellationToken);
    }

    internal static bool IsTransientRetryable(Exception exception)
    {
        if (ReservationCounterInitRace.IsMatch(exception))
        {
            return true;
        }

        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqliteException sqlite
                && ((int)sqlite.SqliteErrorCode == 5 || (int)sqlite.SqliteExtendedErrorCode == 517))
            {
                return true;
            }

            if (current is SqlException sql && sql.Number == 1205)
            {
                return true;
            }
        }

        return false;
    }
}
