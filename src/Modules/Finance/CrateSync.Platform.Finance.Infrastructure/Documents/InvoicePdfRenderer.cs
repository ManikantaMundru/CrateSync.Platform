using System.Globalization;
using CrateSync.Platform.Finance.Application.Receivables.Documents;
using Microsoft.Extensions.Configuration;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CrateSync.Platform.Finance.Infrastructure.Documents;

internal sealed class InvoicePdfRenderer(IConfiguration configuration) : IInvoicePdfRenderer
{
    private static readonly object LicenseGate = new();

    private LicenseType? ConfiguredLicense =>
        configuration["Documents:QuestPdfLicense"] switch
        {
            "Community" => LicenseType.Community,
            "Professional" => LicenseType.Professional,
            "Enterprise" => LicenseType.Enterprise,
            _ => null
        };

    public bool IsConfigured => ConfiguredLicense.HasValue;

    public byte[] Render(InvoiceDocument invoice)
    {
        var license = ConfiguredLicense
            ?? throw new InvalidOperationException("Configure an eligible QuestPDF license first.");

        lock (LicenseGate)
        {
            QuestPDF.Settings.License = license;
            return Build(invoice);
        }
    }

    private static byte[] Build(InvoiceDocument invoice)
    {
        var snapshot = invoice.Snapshot;
        var accent = ValidColour(snapshot.BrandColour) ? snapshot.BrandColour! : "#284B63";
        string Money(decimal value) => value.ToString("N2", CultureInfo.InvariantCulture);
        string Date(DateTimeOffset value) => FormatDate(value, snapshot);

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(32);
                page.DefaultTextStyle(style => style.FontSize(10));
                page.Header().Column(header =>
                {
                    header.Item().Row(row =>
                    {
                        row.RelativeItem().Column(company =>
                        {
                            if (snapshot.Logo is { Length: > 0 })
                                company.Item().Width(100).Height(52).Image(snapshot.Logo).FitArea();
                            company.Item().Text(snapshot.Seller.Name).FontSize(17).Bold().FontColor(accent);
                        });
                        row.RelativeItem().AlignRight().Column(details =>
                        {
                            details.Item().AlignRight().Text(invoice.Status == "Void" ? "VOID INVOICE" : "INVOICE")
                                .FontSize(22).Bold().FontColor(accent);
                            details.Item().AlignRight().Text(invoice.InvoiceNumber).Bold();
                            details.Item().AlignRight().Text($"Issued: {Date(invoice.InvoiceDateUtc)}");
                            details.Item().AlignRight().Text($"Due: {(invoice.DueAtUtc.HasValue ? Date(invoice.DueAtUtc.Value) : "Not specified")}");
                        });
                    });
                    header.Item().PaddingTop(8).LineHorizontal(1).LineColor(accent);
                });

                page.Content().PaddingVertical(12).Column(column =>
                {
                    column.Spacing(10);
                    if (invoice.IsLegacyReconstruction)
                        column.Item().Background("#FFF4D6").Padding(8).Text(
                            "Historical reconstruction: company, customer and product details reflect current records, not verified details at issue. Payment instructions omitted.");

                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Column(party => WriteParty(party, "FROM", snapshot.Seller, "Registration"));
                        row.ConstantItem(16);
                        row.RelativeItem().Column(party => WriteParty(party, "BILL TO", snapshot.Customer, "Commercial ID"));
                    });
                    column.Item().Text($"Order: {invoice.OrderReference}  |  Currency: {invoice.Currency}");

                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(4);
                            columns.RelativeColumn();
                            columns.RelativeColumn(1.1f);
                            columns.RelativeColumn(1.5f);
                            columns.RelativeColumn(1.5f);
                        });
                        table.Header(header =>
                        {
                            foreach (var title in new[] { "Description", "Qty", "Pack size", "Unit price", "Amount" })
                                header.Cell().Background(accent).Padding(5).Text(title).FontColor("#FFFFFF").Bold();
                        });
                        foreach (var line in snapshot.Lines)
                        {
                            table.Cell().BorderBottom(0.5f).BorderColor("#DDDDDD").Padding(5).Text(line.Description);
                            table.Cell().Padding(5).AlignRight().Text(line.Quantity.ToString(CultureInfo.InvariantCulture));
                            table.Cell().Padding(5).AlignRight().Text(line.PackSize.ToString("0.###", CultureInfo.InvariantCulture));
                            table.Cell().Padding(5).AlignRight().Text(Money(line.UnitPrice));
                            table.Cell().Padding(5).AlignRight().Text(Money(line.LineTotal));
                        }
                    });

                    column.Item().AlignRight().Width(240).Column(totals =>
                    {
                        totals.Spacing(4);
                        WriteTotal(totals, "Original invoice total", Money(invoice.Total), true);
                        WriteTotal(totals, "Credits issued", Money(invoice.Credits));
                        WriteTotal(totals, "Payments received", Money(invoice.Paid));
                        WriteTotal(totals, "Outstanding balance", Money(invoice.Outstanding), true);
                        if (invoice.RefundLiability > 0)
                            WriteTotal(totals, "Refund liability", Money(invoice.RefundLiability));
                        totals.Item().Text($"Balance as at {Date(invoice.BalanceAsOfUtc)} (live)").FontSize(8);
                    });

                    column.Item().Text("Tax is not separately calculated or represented in this document.").FontSize(9);
                    if (invoice.Status != "Void")
                    {
                        AddSection(column, "Bank details", snapshot.BankDetails);
                        AddSection(column, "Payment instructions", snapshot.PaymentInstructions);
                    }
                    AddSection(column, "Notes", snapshot.Footer);
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static void WriteParty(ColumnDescriptor column, string heading, InvoiceParty party, string identifierLabel)
    {
        column.Item().Text(heading).Bold();
        column.Item().Text(party.Name).Bold();
        if (!string.IsNullOrWhiteSpace(party.Address)) column.Item().Text(party.Address);
        if (!string.IsNullOrWhiteSpace(party.Identifier)) column.Item().Text($"{identifierLabel}: {party.Identifier}");
        if (!string.IsNullOrWhiteSpace(party.TaxNumber)) column.Item().Text($"Tax ID: {party.TaxNumber}");
        if (!string.IsNullOrWhiteSpace(party.Email)) column.Item().Text(party.Email);
        if (!string.IsNullOrWhiteSpace(party.Phone)) column.Item().Text(party.Phone);
    }

    private static void WriteTotal(ColumnDescriptor column, string label, string value, bool bold = false)
    {
        column.Item().Row(row =>
        {
            var left = row.RelativeItem().Text(label);
            var right = row.RelativeItem().AlignRight().Text(value);
            if (bold) { left.Bold(); right.Bold(); }
        });
    }

    private static void AddSection(ColumnDescriptor column, string title, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;
        column.Item().Text(title).Bold();
        column.Item().Text(value);
    }

    private static bool ValidColour(string? value) =>
        value is { Length: 7 } && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);

    private static string FormatDate(DateTimeOffset value, InvoiceDocumentSnapshot snapshot)
    {
        if (!string.IsNullOrWhiteSpace(snapshot.TimeZone) &&
            TimeZoneInfo.TryFindSystemTimeZoneById(snapshot.TimeZone, out var zone))
            value = TimeZoneInfo.ConvertTime(value, zone);
        else
            value = value.ToUniversalTime();

        var format = snapshot.DateFormat is "dd/MM/yyyy" or "yyyy-MM-dd" or "MM/dd/yyyy" or "yyyy/MM/dd"
            ? snapshot.DateFormat : "yyyy-MM-dd";
        return value.ToString(format, CultureInfo.InvariantCulture);
    }
}
