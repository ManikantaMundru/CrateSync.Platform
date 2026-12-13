using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Reports.Infrastructure.Persistence;

public sealed class ReportsDbContext(DbContextOptions<ReportsDbContext> options) : DbContext(options)
{
    public DbSet<RecipientEntry> Recipients => Set<RecipientEntry>();

    public DbSet<ReportEmailPreference> EmailPreferences => Set<ReportEmailPreference>();

    public DbSet<ReportSchedule> Schedules => Set<ReportSchedule>();
    public DbSet<ReportDelivery> Deliveries => Set<ReportDelivery>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("reports");
        var entity = modelBuilder.Entity<RecipientEntry>();
        entity.ToTable("Recipients");
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id).ValueGeneratedNever();
        entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Email).HasMaxLength(254).IsRequired();
        entity.Property(x => x.NormalizedEmail).HasMaxLength(254).IsRequired();
        entity.Property(x => x.Department).HasMaxLength(100);
        entity.HasIndex(x => new { x.TenantId, x.NormalizedEmail }).IsUnique();
        var preference = modelBuilder.Entity<ReportEmailPreference>();
        preference.ToTable("EmailPreferences");
        preference.HasKey(x => x.TenantId);
        preference.Property(x => x.TenantId).ValueGeneratedNever();
        var schedule = modelBuilder.Entity<ReportSchedule>();
        schedule.ToTable("Schedules");
        schedule.HasKey(x => x.Id);
        schedule.Property(x => x.Id).ValueGeneratedNever();
        schedule.Property(x => x.ReportId).HasMaxLength(100).IsRequired();
        schedule.HasIndex(x => new { x.TenantId, x.Enabled });
        var delivery = modelBuilder.Entity<ReportDelivery>();
        delivery.ToTable("Deliveries");
        delivery.HasKey(x => new { x.ScheduleId, x.LocalDate });
        delivery.Property(x => x.Status).HasMaxLength(30).IsRequired();
        delivery.HasIndex(x => new { x.TenantId, x.LocalDate });
        base.OnModelCreating(modelBuilder);
    }
}
