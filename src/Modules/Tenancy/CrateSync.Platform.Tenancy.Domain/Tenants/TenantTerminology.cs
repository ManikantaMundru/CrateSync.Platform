using System.Collections.Frozen;

namespace CrateSync.Platform.Tenancy.Domain.Tenants;

public static class TenantTerminology
{
    public const int MaximumLabelLength = 40;

    public static IReadOnlySet<string> SupportedKeys { get; } =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "products",
            "warehouses",
            "suppliers",
            "customers",
            "inboundShipments",
            "inventory",
            "sales",
            "dashboard",
            "finance",
            "users",
        }.ToFrozenSet(StringComparer.Ordinal);

    public static bool IsValid(string key, string? value) =>
        SupportedKeys.Contains(key) &&
        (value is null || (value.Length <= MaximumLabelLength &&
            !value.Any(char.IsControl) &&
            !value.Any(character => char.GetUnicodeCategory(character) == System.Globalization.UnicodeCategory.Format)));
}
