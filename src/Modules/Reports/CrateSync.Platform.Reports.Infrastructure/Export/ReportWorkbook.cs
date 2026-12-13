using ClosedXML.Excel;
using CrateSync.Platform.Reports.Application.RunReport;

namespace CrateSync.Platform.Reports.Infrastructure.Export;

public sealed class ReportWorkbook : IReportWorkbook
{
    public byte[] Create(ReportResult result, ReportFilter filter)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Report");
        var columns = result.Report.Columns;
        sheet.Cell(1, 1).Value = result.Report.Title;
        var title = sheet.Range(1, 1, 1, columns.Count).Merge();
        title.Style.Font.Bold = true;
        title.Style.Font.FontSize = 18;
        sheet.Cell(2, 1).Value = result.Report.Description;
        sheet.Range(2, 1, 2, columns.Count).Merge();
        sheet.Cell(3, 1).Value = $"Generated UTC: {result.AsOfUtc:u}";
        sheet.Cell(4, 1).Value = filter.FromUtc.HasValue
            ? $"Period UTC: {filter.FromUtc:yyyy-MM-dd} to {filter.ToUtc?.AddDays(-1):yyyy-MM-dd} inclusive"
            : "Current snapshot; not a historical balance.";
        sheet.Cell(5, 1).Value = $"Rows: {result.Rows.Count}; Warehouse: {filter.WarehouseId?.ToString() ?? "All / not applicable"}";
        const int header = 7;

        for (var index = 0; index < columns.Count; index++)
        {
            sheet.Cell(header, index + 1).Value = columns[index].Label;
            sheet.Column(index + 1).Width = columns[index].Type == "datetime" ? 23 : 20;
        }

        for (var row = 0; row < result.Rows.Count; row++)
        {
            for (var column = 0; column < columns.Count; column++)
            {
                var cell = sheet.Cell(header + row + 1, column + 1);
                switch (result.Rows[row][column])
                {
                    case null: break;
                    case DateTimeOffset timestamp:
                        cell.Value = timestamp.UtcDateTime;
                        cell.Style.DateFormat.Format = "yyyy-mm-dd hh:mm";
                        break;
                    case int number: cell.Value = number; break;
                    case long number: cell.Value = number; break;
                    case decimal number:
                        cell.Value = (double)number;
                        cell.Style.NumberFormat.Format = "#,##0.00";
                        break;
                    default:
                        // Assign text as a value, never as an Excel formula.
                        cell.Value = Convert.ToString(result.Rows[row][column], System.Globalization.CultureInfo.InvariantCulture) ?? "";
                        break;
                }
            }
        }

        var heading = sheet.Range(header, 1, header, columns.Count);
        heading.Style.Fill.BackgroundColor = XLColor.FromHtml("#183B4E");
        heading.Style.Font.FontColor = XLColor.White;
        heading.Style.Font.Bold = true;
        if (result.Rows.Count > 0)
            sheet.Range(header, 1, header + result.Rows.Count, columns.Count).SetAutoFilter();
        sheet.SheetView.FreezeRows(header);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
