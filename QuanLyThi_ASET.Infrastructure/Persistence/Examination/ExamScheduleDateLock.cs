using System.Data;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using QuanLyThi_ASET.Application.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Examination;

/// <summary>
/// Serializes concurrent examination scheduling, room allocation, and invigilator/lecturer assignment checks per exam date
/// using transaction-scoped SQL Server application locks (FR-EX-014, modeled after Slice 3A's ScheduleDateLock).
/// Other dates remain completely unblocked; dates are always locked in ascending order to prevent deadlocks.
/// </summary>
internal static class ExamScheduleDateLock
{
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(10);

    // sp_getapplock results: 0 and 1 mean granted.
    private const int TimedOut = -1;
    private const int DeadlockVictim = -3;

    public static async Task AcquireAsync(
        ExaminationDbContext examinationDb,
        IEnumerable<DateOnly> dates,
        CancellationToken cancellationToken)
    {
        var distinctOrderedDates = dates.Distinct().Order().ToList();
        if (distinctOrderedDates.Count == 0)
        {
            return;
        }

        var transaction = examinationDb.Database.CurrentTransaction?.GetDbTransaction() as SqlTransaction
            ?? throw new InvalidOperationException("Examination schedule date locks require an active SQL transaction.");

        var waited = Stopwatch.StartNew();
        foreach (var date in distinctOrderedDates)
        {
            var remaining = MaxWait - waited.Elapsed;
            var result = await RequestAsync(transaction, date, remaining, cancellationToken);

            if (result is TimedOut or DeadlockVictim)
            {
                throw new ConcurrencyAppException($"Có cán bộ khác đang xếp lịch thi vào ngày {date:dd/MM/yyyy}, vui lòng thử lại.");
            }

            if (result < 0)
            {
                throw new InvalidOperationException($"sp_getapplock failed with result {result} for ExaminationSchedule:{date:yyyy-MM-dd}.");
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
        command.Parameters.AddWithValue("@Resource", $"ExaminationSchedule:{date:yyyy-MM-dd}");
        command.Parameters.AddWithValue("@LockMode", "Exclusive");
        command.Parameters.AddWithValue("@LockOwner", "Transaction");
        command.Parameters.AddWithValue("@LockTimeout", (int)Math.Max(0, maxWait.TotalMilliseconds));
        var result = command.Parameters.Add("@Result", SqlDbType.Int);
        result.Direction = ParameterDirection.ReturnValue;

        await command.ExecuteNonQueryAsync(cancellationToken);
        return (int)result.Value;
    }
}
