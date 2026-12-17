using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Common;

/// <summary>
/// Holds a single shared SqlConnection and optional SqlTransaction per unit-of-work DI scope,
/// allowing all 7 bounded DbContexts to execute inside one local ACID SQL transaction without MSDTC (ADR-009).
/// </summary>
public sealed class SharedSqlConnectionHolder(string connectionString) : IAsyncDisposable, IDisposable
{
    private readonly List<DbContext> _registeredContexts = [];
    private SqlConnection? _connection;

    public SqlTransaction? ActiveTransaction { get; private set; }

    public SqlConnection GetOrCreateConnection()
    {
        _connection ??= new SqlConnection(connectionString);
        return _connection;
    }

    public void RegisterContext(DbContext context)
    {
        if (!_registeredContexts.Contains(context))
        {
            _registeredContexts.Add(context);
        }

        if (ActiveTransaction is not null && context.Database.CurrentTransaction is null)
        {
            context.Database.UseTransaction(ActiveTransaction);
        }
    }

    public async Task<SqlTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (ActiveTransaction is not null)
        {
            return ActiveTransaction;
        }

        var connection = GetOrCreateConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        ActiveTransaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        foreach (var context in _registeredContexts)
        {
            await context.Database.UseTransactionAsync(ActiveTransaction, cancellationToken);
        }

        return ActiveTransaction;
    }

    public async Task ClearTransactionAsync()
    {
        foreach (var context in _registeredContexts)
        {
            if (context.Database.CurrentTransaction is not null)
            {
                await context.Database.UseTransactionAsync(null);
            }
        }

        if (ActiveTransaction is not null)
        {
            await ActiveTransaction.DisposeAsync();
            ActiveTransaction = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (ActiveTransaction is not null)
        {
            await ActiveTransaction.DisposeAsync();
            ActiveTransaction = null;
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    public void Dispose()
    {
        ActiveTransaction?.Dispose();
        ActiveTransaction = null;
        _connection?.Dispose();
        _connection = null;
    }
}

/// <summary>
/// Executes multi-DbContext mutations atomically over the scope's shared SqlConnection/SqlTransaction (ADR-009).
/// </summary>
public sealed class SharedConnectionTransactionCoordinator(
    SharedSqlConnectionHolder connectionHolder) : ITransactionCoordinator
{
    public async Task<TResponse> ExecuteInTransactionAsync<TResponse>(
        Func<CancellationToken, Task<TResponse>> action,
        CancellationToken cancellationToken = default)
    {
        if (connectionHolder.ActiveTransaction is not null)
        {
            return await action(cancellationToken);
        }

        var transaction = await connectionHolder.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await action(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
        finally
        {
            await connectionHolder.ClearTransactionAsync();
        }
    }
}
