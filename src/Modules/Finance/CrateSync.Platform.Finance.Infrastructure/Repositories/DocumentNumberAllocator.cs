using System.Data.Common;
using CrateSync.Platform.Finance.Domain.Settings;
using Dapper;

namespace CrateSync.Platform.Finance.Infrastructure.Repositories;

internal static class DocumentNumberAllocator
{
    internal static async Task LockAsync(
        DbConnection connection, DbTransaction transaction, string resource, CancellationToken ct)
    {
        const string sql = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = @Resource,
                @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
            SELECT @result;
            """;
        var result = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(sql, new { Resource = resource }, transaction, cancellationToken: ct));

        if (result < 0)
            throw new InvalidOperationException("Document numbering is busy. Retry.");
    }

    // The caller must hold the tenant/document application lock until its transaction commits.
    internal static async Task<string> NextAsync(
        DbConnection connection, DbTransaction transaction, Guid tenantId,
        string documentType, string prefix, string format, DateTimeOffset date, CancellationToken ct)
    {
        const string sql = """
            UPDATE finance.DocumentSequences WITH (UPDLOCK, HOLDLOCK)
            SET LastNumber = LastNumber + 1
            OUTPUT INSERTED.LastNumber
            WHERE TenantId = @TenantId AND DocumentType = @DocumentType;
            """;

        var parameters = new { TenantId = tenantId, DocumentType = documentType };
        for (var attempt = 0; attempt < 1000; attempt++)
        {
            var number = await connection.QuerySingleOrDefaultAsync<long?>(
                new CommandDefinition(sql, parameters, transaction, cancellationToken: ct));

            if (!number.HasValue)
            {
                await connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO finance.DocumentSequences (TenantId, DocumentType, LastNumber)
                    VALUES (@TenantId, @DocumentType, 1);
                    """, parameters, transaction, cancellationToken: ct));
                number = 1;
            }

            var candidate = DocumentSequence.Format(prefix, format, date, number.Value);
            var check = documentType == "Invoice"
                ? """
                    SELECT COUNT(*) FROM finance.CustomerInvoices
                    WHERE TenantId = @TenantId AND InvoiceNumber = @Candidate;
                    """
                : """
                    SELECT COUNT(*) FROM finance.CustomerCreditNotes n
                    INNER JOIN finance.CustomerInvoices i ON i.Id = n.CustomerInvoiceId
                    WHERE i.TenantId = @TenantId AND n.DocumentNumber = @Candidate;
                    """;

            if (await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                check, new { TenantId = tenantId, Candidate = candidate }, transaction, cancellationToken: ct)) == 0)
                return candidate;
        }

        throw new InvalidOperationException("Unable to allocate an unused document number.");
    }
}
