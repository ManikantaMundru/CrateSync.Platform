using System.Data.Common;
using CrateSync.Platform.Finance.Application.Receivables.Documents;
using CrateSync.Platform.Finance.Application.Settings;
using CrateSync.Platform.Finance.Domain.Receivables;
using Dapper;

namespace CrateSync.Platform.Finance.Infrastructure.Read;

internal static class InvoiceSnapshotReader
{
    private sealed record SellerRow(
        string Name, string? LegalName, string? RegistrationNumber,
        string? TaxNumber, string? BillingAddress, string? Email,
        string? Phone, string? BrandColour, string? DateFormat, string? TimeZone);

    private sealed record CustomerRow(
        string Name, string? CommercialIdentifier, string? AddressLine1,
        string? AddressLine2, string? City, string? StateOrProvince,
        string? PostalCode, string? Country, string? Email, string? Phone);

    private sealed record ProductRow(Guid Id, string ProductName, string VarietyName);

    internal static async Task<InvoiceDocumentSnapshot> ReadAsync(
        DbConnection connection,
        DbTransaction transaction,
        CustomerInvoice invoice,
        FinanceSettingsData settings,
        CancellationToken ct)
    {
        const string sellerSql = """
            SELECT t.Name, s.LegalName, s.RegistrationNumber, s.TaxNumber,
                   s.BillingAddress, s.Email, s.Phone, s.BrandColour, s.DateFormat, s.TimeZone
            FROM tenancy.Tenants t
            LEFT JOIN tenancy.TenantSettings s ON s.TenantId = t.Id
            WHERE t.Id = @TenantId;
            """;

        const string customerSql = """
            SELECT Name, CommercialIdentifier, AddressLine1, AddressLine2,
                   City, StateOrProvince, PostalCode, Country, Email, Phone
            FROM partners.Customers
            WHERE TenantId = @TenantId AND Id = @CustomerId;
            """;

        const string productsSql = """
            SELECT v.Id, p.Name AS ProductName, v.Name AS VarietyName
            FROM catalog.ProductVarieties v
            INNER JOIN catalog.Products p ON p.Id = v.ProductId
            WHERE p.TenantId = @TenantId AND v.Id IN @Ids;
            """;

        var seller = await connection.QuerySingleOrDefaultAsync<SellerRow>(
            new CommandDefinition(sellerSql, new { invoice.TenantId }, transaction, cancellationToken: ct));
        var customer = await connection.QuerySingleOrDefaultAsync<CustomerRow>(
            new CommandDefinition(customerSql, new { invoice.TenantId, invoice.CustomerId }, transaction, cancellationToken: ct));
        var products = (await connection.QueryAsync<ProductRow>(
            new CommandDefinition(productsSql, new
            {
                invoice.TenantId,
                Ids = invoice.Lines.Select(line => line.ProductVarietyId).Distinct().ToArray()
            }, transaction, cancellationToken: ct))).ToDictionary(product => product.Id);

        var logo = await connection.QuerySingleOrDefaultAsync<byte[]>(
            new CommandDefinition("""
                SELECT Content FROM tenancy.TenantAssets
                WHERE TenantId = @TenantId AND AssetType = 'Logo';
                """, new { invoice.TenantId }, transaction, cancellationToken: ct));

        var sellerParty = new InvoiceParty(
            seller?.LegalName ?? seller?.Name ?? "Company details unavailable",
            seller?.BillingAddress, seller?.RegistrationNumber, seller?.TaxNumber,
            seller?.Email, seller?.Phone);

        var address = customer is null ? null : string.Join("\n", new[]
        {
            customer.AddressLine1, customer.AddressLine2, customer.City,
            customer.StateOrProvince, customer.PostalCode, customer.Country
        }.Where(value => !string.IsNullOrWhiteSpace(value)));

        var customerParty = new InvoiceParty(
            customer?.Name ?? "Customer details unavailable",
            address, customer?.CommercialIdentifier, null, customer?.Email, customer?.Phone);

        var lines = invoice.Lines.Select(line =>
        {
            var description = products.TryGetValue(line.ProductVarietyId, out var product)
                ? $"{product.ProductName} / {product.VarietyName}"
                : $"Product variety {line.ProductVarietyId:D}";

            return new InvoiceDocumentLine(line.ProductVarietyId, description,
                line.Quantity, line.PackSize, line.UnitPrice.Amount, line.LineTotal);
        }).ToArray();

        return new InvoiceDocumentSnapshot(1, sellerParty, customerParty, seller?.BrandColour,
            logo, settings.BankDetails, settings.PaymentInstructions, settings.InvoiceFooter,
            seller?.DateFormat, seller?.TimeZone, lines);
    }
}
