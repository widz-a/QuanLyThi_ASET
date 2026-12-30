using System.Data;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using QuanLyThi_ASET.Application.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic;

/// <summary>
/// Lets one command at a time check for conflicts and write lessons on a given day (FR-TT-005).
/// Other days stay free. The locks belong to the current transaction and end with it.
/// </summary>
internal static class ScheduleDateLock
{
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(10);

    // sp_getapplock results: 0 and 1 mean granted.
    private const int TimedOut = -1;
    private const int DeadlockVictim = -3;

    /// <summary>
    /// Takes every day a command needs, earliest first so two commands never wait for each other.
    /// Call once per command, before its first write; read the data to check only afterwards.
    /// </summary>
    public static async Task AcquireAsync(
        AcademicDbContext academicDb,
        IEnumerable<DateOnly> dates,
        CancellationToken cancellationToken)
    {
        var transaction = academicDb.Database.CurrentTransaction?.GetDbTransaction() as SqlTransaction
            ?? throw new InvalidOperationException("Schedule date locks need an open transaction.");

        var waited = Stopwatch.StartNew();
        foreach (var date in dates.Distinct().Order())
        {
            var remaining = MaxWait - waited.Elapsed;
            var result = await RequestAsync(transaction, date, remaining, cancellationToken);

            if (result is TimedOut or DeadlockVictim)
            {
                throw new ConcurrencyAppException($"Có người đang xếp lịch ngày này, vui lòng thử lại ({date:dd/MM/yyyy}).");
            }

            if (result < 0)
            {
                throw new InvalidOperationException($"sp_getapplock failed with result {result} for {date:yyyy-MM-dd}.");
            }
        }
    }

    private static async Task<int> RequestAsync(
        SqlTransaction transaction,
        DateOnly date,
        TimeSpan maxWait,
        CancellationToken cancellationToken)
    {
        await using var command = transaction.Connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandType = CommandType.StoredProcedure;
        command.CommandText = "sp_getapplock";
        command.Parameters.AddWithValue("@Resource", $"TeachingSchedule:{date:yyyy-MM-dd}");
        command.Parameters.AddWithValue("@LockMode", "Exclusive");
        command.Parameters.AddWithValue("@LockOwner", "Transaction");
        command.Parameters.AddWithValue("@LockTimeout", (int)Math.Max(0, maxWait.TotalMilliseconds));
        var result = command.Parameters.Add("@Result", SqlDbType.Int);
        result.Direction = ParameterDirection.ReturnValue;

        await command.ExecuteNonQueryAsync(cancellationToken);
        return (int)result.Value;
    }
}
