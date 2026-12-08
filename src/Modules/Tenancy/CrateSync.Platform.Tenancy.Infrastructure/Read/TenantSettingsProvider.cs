using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Tenancy.Application.Abstractions;
using CrateSync.Platform.Tenancy.Contracts;
using Dapper;
using Microsoft.Extensions.Caching.Memory;

namespace CrateSync.Platform.Tenancy.Infrastructure.Read;

internal sealed class TenantSettingsProvider(
    ISqlConnectionFactory connectionFactory,
    IMemoryCache cache)
    : ITenantSettingsProvider, ITenantSettingsCacheInvalidator
{
    private static readonly SemaphoreSlim[] Gates =
        Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private static string Key(Guid tenantId) => $"cratesync:tenant:{tenantId:D}:settings";

    private static SemaphoreSlim Gate(Guid tenantId) =>
        Gates[(int)((uint)tenantId.GetHashCode() % (uint)Gates.Length)];

    public async Task<TenantSettingsSnapshot?> GetAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
            return null;

        var key = Key(tenantId);
        if (cache.TryGetValue<TenantSettingsSnapshot>(key, out var cached))
            return cached;

        var gate = Gate(tenantId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (cache.TryGetValue<TenantSettingsSnapshot>(key, out cached))
                return cached;

            const string sql = """
                SELECT TenantId,
                       LegalName,
                       RegistrationNumber,
                       TaxNumber,
                       BillingAddress,
                       Email,
                       Phone,
                       LogoUrl,
                       BrandColour,
                       BaseCurrency,
                       CountryCode,
                       Locale,
                       TimeZone,
                       DateFormat,
                       TerminologyJson
                FROM tenancy.TenantSettings
                WHERE TenantId = @TenantId;
                """;

            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var settings = await connection.QuerySingleOrDefaultAsync<TenantSettingsSnapshot>(
                new CommandDefinition(sql, new { TenantId = tenantId }, cancellationToken: cancellationToken));

            if (settings is not null)
                cache.Set(key, settings, TimeSpan.FromMinutes(5));

            return settings;
        }
        finally
        {
            gate.Release();
        }
    }

    public void Invalidate(Guid tenantId)
    {
        var gate = Gate(tenantId);
        gate.Wait();
        try
        {
            cache.Remove(Key(tenantId));
        }
        finally
        {
            gate.Release();
        }
    }
}
