using System.Data.Common;
using Dapper;

namespace CrateSync.Platform.Sales.Infrastructure.Outbox;

internal static class SalesOutboxLock
{
    public static async Task<bool> TryAcquireAsync(
        DbConnection connection,
        DbTransaction transaction,
        CancellationToken cancellationToken)
    {
        var result = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock
                @Resource = 'CrateSync:Sales:Outbox',
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 0;
            SELECT @result;
            """, transaction: transaction, cancellationToken: cancellationToken));

        if (result == -1)
            return false;

        if (result < 0)
            throw new InvalidOperationException("Unable to acquire the Sales outbox lock.");

        return true;
    }
}
