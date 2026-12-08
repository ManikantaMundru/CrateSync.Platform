namespace CrateSync.Platform.Api.Requests.Tenancy;

public sealed record UpdateRegionalSettingsRequest(
    string? BaseCurrency,
    string? CountryCode,
    string? Locale,
    string? TimeZone,
    string? DateFormat);
