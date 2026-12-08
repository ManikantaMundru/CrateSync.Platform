using CrateSync.Platform.Tenancy.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrateSync.Platform.Tenancy.Infrastructure.Persistence.Configurations;

internal sealed class TenantConfiguration
    : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("Tenants", "tenancy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(
                id => id.Value,
                value => TenantId.From(value));

        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Ignore(x => x.LegalName);
        builder.Ignore(x => x.RegistrationNumber);
        builder.Ignore(x => x.TaxNumber);
        builder.Ignore(x => x.BillingAddress);
        builder.Ignore(x => x.Email);
        builder.Ignore(x => x.Phone);
        builder.Ignore(x => x.LogoUrl);
        builder.Ignore(x => x.BrandColour);

        builder.OwnsOne(x => x.Settings, settings =>
        {
            settings.ToTable("TenantSettings", "tenancy");

            settings.Property<TenantId>("TenantId")
                .HasConversion(id => id.Value, value => TenantId.From(value));
            settings.WithOwner().HasForeignKey("TenantId");
            settings.HasKey("TenantId");

            settings.Property(x => x.LegalName).HasMaxLength(200);
            settings.Property(x => x.RegistrationNumber).HasMaxLength(100);
            settings.Property(x => x.TaxNumber).HasMaxLength(100);
            settings.Property(x => x.BillingAddress).HasMaxLength(500);
            settings.Property(x => x.Email).HasMaxLength(254);
            settings.Property(x => x.Phone).HasMaxLength(50);
            settings.Property(x => x.LogoUrl).HasMaxLength(1000);
            settings.Property(x => x.BrandColour).HasMaxLength(7);
            settings.Property(x => x.BaseCurrency).HasMaxLength(3);
            settings.Property(x => x.CountryCode).HasMaxLength(2);
            settings.Property(x => x.Locale).HasMaxLength(35);
            settings.Property(x => x.TimeZone).HasMaxLength(100);
            settings.Property(x => x.DateFormat).HasMaxLength(20);
            settings.Property(x => x.TerminologyJson).HasColumnType("nvarchar(max)");
        });

        builder.Navigation(x => x.Settings).IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired();

        builder.Property(x => x.UpdatedAtUtc)
            .IsRequired();

        builder.HasIndex(x => x.Name)
            .IsUnique();

        builder.HasIndex(x => x.Status);
    }
}
