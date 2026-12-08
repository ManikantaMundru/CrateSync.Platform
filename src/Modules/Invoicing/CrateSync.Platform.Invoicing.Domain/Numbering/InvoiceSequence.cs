using System.Globalization;

namespace CrateSync.Platform.Invoicing.Domain.Numbering;

public sealed class InvoiceSequence
{
    private InvoiceSequence()
    {
    }

    public Guid TenantId { get; private set; }
    public long LastNumber { get; private set; }

    public static string Format(string prefix, string format, DateTimeOffset issuedAtUtc, long number)
    {
        if (number <= 0)
            throw new ArgumentOutOfRangeException(nameof(number));
        if (string.IsNullOrWhiteSpace(prefix) || prefix.Length > 20 ||
            !prefix.All(character => char.IsAsciiLetterUpper(character) || char.IsAsciiDigit(character) || character == '-'))
            throw new ArgumentException("Invalid invoice prefix.", nameof(prefix));

        var sequence = number.ToString("D6", CultureInfo.InvariantCulture);
        var date = issuedAtUtc.UtcDateTime;
        return format switch
        {
            "Simple" => $"{prefix}-{sequence}",
            "Year" => $"{prefix}-{date.ToString("yyyy", CultureInfo.InvariantCulture)}-{sequence}",
            "Month" => $"{prefix}-{date.ToString("yyyy-MM", CultureInfo.InvariantCulture)}-{sequence}",
            _ => throw new ArgumentException("Unsupported invoice number format.", nameof(format))
        };
    }
}
