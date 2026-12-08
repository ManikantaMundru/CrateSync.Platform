using CrateSync.Platform.BuildingBlocks.Domain;
using CrateSync.Platform.Tenancy.Domain.Tenants.Events;

namespace CrateSync.Platform.Tenancy.Domain.Tenants;

public sealed class Tenant : AggregateRoot<TenantId>
{
    private Tenant()
    {
        Name = null!;
    }

    private Tenant(
        TenantId id,
        string name,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        Name = NormalizeName(name);
        Status = TenantStatus.Active;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;

        RaiseDomainEvent(new TenantCreatedDomainEvent(
            Id,
            Name,
            createdAtUtc));
    }

    public string Name { get; private set; }
    public string? LegalName { get; private set; }
    public string? RegistrationNumber { get; private set; }
    public string? TaxNumber { get; private set; }
    public string? BillingAddress { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? LogoUrl { get; private set; }
    public string? BrandColour { get; private set; }
    public TenantStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Tenant Create(
        string name,
        DateTimeOffset createdAtUtc) =>
        new(TenantId.New(), name, createdAtUtc);

    public void Rename(
        string name,
        DateTimeOffset occurredAtUtc)
    {
        Name = NormalizeName(name);
        UpdatedAtUtc = occurredAtUtc;
    }

    public void UpdateCompanySettings(
        string? legalName,
        string? registrationNumber,
        string? taxNumber,
        string? billingAddress,
        string? email,
        string? phone,
        string? logoUrl,
        string? brandColour,
        DateTimeOffset occurredAtUtc)
    {
        LegalName = NormalizeOptional(legalName, 200);
        RegistrationNumber = NormalizeOptional(registrationNumber, 100);
        TaxNumber = NormalizeOptional(taxNumber, 100);
        BillingAddress = NormalizeOptional(billingAddress, 500);
        Email = NormalizeOptional(email, 254);
        Phone = NormalizeOptional(phone, 50);
        LogoUrl = NormalizeOptional(logoUrl, 1000);
        BrandColour = NormalizeOptional(brandColour, 7);
        UpdatedAtUtc = occurredAtUtc;
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        value = value.Trim();

        if (value.Length > maxLength)
            throw new ArgumentException($"Value cannot exceed {maxLength} characters.");

        return value;
    }

    public void Activate(DateTimeOffset occurredAtUtc)
    {
        if (Status == TenantStatus.Active)
            return;

        Status = TenantStatus.Active;
        UpdatedAtUtc = occurredAtUtc;

        RaiseDomainEvent(new TenantActivatedDomainEvent(
            Id,
            occurredAtUtc));
    }

    public void Deactivate(DateTimeOffset occurredAtUtc)
    {
        if (Status == TenantStatus.Inactive)
            return;

        Status = TenantStatus.Inactive;
        UpdatedAtUtc = occurredAtUtc;

        RaiseDomainEvent(new TenantDeactivatedDomainEvent(
            Id,
            occurredAtUtc));
    }

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Tenant name is required.", nameof(name));

        name = name.Trim();

        if (name.Length > 200)
            throw new ArgumentException(
                "Tenant name cannot exceed 200 characters.",
                nameof(name));

        return name;
    }
}
