using System.Globalization;

namespace CrateSync.Platform.Finance.Domain.Settings;

public sealed class DocumentSequence
{
    private DocumentSequence() { }

    public Guid TenantId { get; private set; }
    public string DocumentType { get; private set; } = null!;
    public long LastNumber { get; private set; }

    public static string Format(string prefix, string format, DateTimeOffset issuedAtUtc, long number)
    {
        if (number <= 0)
            throw new ArgumentOutOfRangeException(nameof(number));

        var sequence = number.ToString("D6", CultureInfo.InvariantCulture);
        var date = issuedAtUtc.UtcDateTime;

        return format switch
        {
            "Simple" => $"{prefix}-{sequence}",
            "Year" => $"{prefix}-{date.ToString("yyyy", CultureInfo.InvariantCulture)}-{sequence}",
            "Month" => $"{prefix}-{date.ToString("yyyy-MM", CultureInfo.InvariantCulture)}-{sequence}",
            _ => throw new ArgumentException("Unsupported document number format.", nameof(format))
        };
    }
}
