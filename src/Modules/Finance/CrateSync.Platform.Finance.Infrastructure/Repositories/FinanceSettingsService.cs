using System.Data.Common;
using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Finance.Application.Settings;
using Dapper;

namespace CrateSync.Platform.Finance.Infrastructure.Repositories;

internal sealed class FinanceSettingsService(
    ISqlConnectionFactory connectionFactory,
    TimeProvider clock) : IFinanceSettingsService
{
    public async Task<FinanceSettingsData> GetAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await ReadAsync(connection, null, tenantId, cancellationToken);
    }

    internal static async Task<FinanceSettingsData> ReadAsync(
        DbConnection connection, DbTransaction? transaction, Guid tenantId, CancellationToken ct)
    {
        const string sql = """
            SELECT DefaultPaymentTermsDays, SequentialInvoices, SequentialCreditNotes,
                   InvoicePrefix, CreditNotePrefix, NumberFormat, DefaultTaxRate,
                   TaxInclusivePricing, BankDetails, PaymentInstructions, InvoiceFooter
            FROM finance.TenantFinanceSettings
            WHERE TenantId = @TenantId;
            """;

        return await connection.QuerySingleOrDefaultAsync<FinanceSettingsData>(
            new CommandDefinition(sql, new { TenantId = tenantId }, transaction, cancellationToken: ct))
            ?? FinanceSettingsData.Default;
    }

    public async Task SaveAsync(Guid tenantId, FinanceSettingsData settings, Guid actor, CancellationToken cancellationToken = default)
    {
        settings = settings.Normalize();
        if (tenantId == Guid.Empty || actor == Guid.Empty || !settings.IsValid())
            throw new ArgumentException("Invalid finance settings.");

        const string sql = """
            UPDATE finance.TenantFinanceSettings WITH (UPDLOCK, SERIALIZABLE)
            SET DefaultPaymentTermsDays = @DefaultPaymentTermsDays,
                SequentialInvoices = @SequentialInvoices, SequentialCreditNotes = @SequentialCreditNotes,
                InvoicePrefix = @InvoicePrefix, CreditNotePrefix = @CreditNotePrefix,
                NumberFormat = @NumberFormat, DefaultTaxRate = @DefaultTaxRate,
                TaxInclusivePricing = @TaxInclusivePricing, BankDetails = @BankDetails,
                PaymentInstructions = @PaymentInstructions, InvoiceFooter = @InvoiceFooter,
                UpdatedAtUtc = @Now, UpdatedBy = @Actor
            WHERE TenantId = @TenantId;

            IF @@ROWCOUNT = 0
                INSERT INTO finance.TenantFinanceSettings
                    (TenantId, DefaultPaymentTermsDays, SequentialInvoices, SequentialCreditNotes,
                     InvoicePrefix, CreditNotePrefix, NumberFormat, DefaultTaxRate, TaxInclusivePricing,
                     BankDetails, PaymentInstructions, InvoiceFooter, UpdatedAtUtc, UpdatedBy)
                VALUES
                    (@TenantId, @DefaultPaymentTermsDays, @SequentialInvoices, @SequentialCreditNotes,
                     @InvoicePrefix, @CreditNotePrefix, @NumberFormat, @DefaultTaxRate, @TaxInclusivePricing,
                     @BankDetails, @PaymentInstructions, @InvoiceFooter, @Now, @Actor);
            """;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            TenantId = tenantId,
            settings.DefaultPaymentTermsDays,
            settings.SequentialInvoices,
            settings.SequentialCreditNotes,
            settings.InvoicePrefix,
            settings.CreditNotePrefix,
            settings.NumberFormat,
            settings.DefaultTaxRate,
            settings.TaxInclusivePricing,
            settings.BankDetails,
            settings.PaymentInstructions,
            settings.InvoiceFooter,
            Now = clock.GetUtcNow(),
            Actor = actor
        }, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }
}
