using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Reports.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ReportsDbContext))]
[Migration("20261213210000_AddReportSchedules")]
partial class AddReportSchedules
{
    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
            modelBuilder.HasDefaultSchema("reports")
                .HasAnnotation("ProductVersion", "10.0.16")
                .HasAnnotation("Relational:MaxIdentifierLength", 128);
            SqlServerModelBuilderExtensions.UseIdentityColumns(modelBuilder);

            modelBuilder.Entity("CrateSync.Platform.Reports.Infrastructure.Persistence.RecipientEntry", b =>
            {
                b.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uniqueidentifier");
                b.Property<Guid>("TenantId").HasColumnType("uniqueidentifier");
                b.Property<string>("Name").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
                b.Property<string>("Email").IsRequired().HasMaxLength(254).HasColumnType("nvarchar(254)");
                b.Property<string>("NormalizedEmail").IsRequired().HasMaxLength(254).HasColumnType("nvarchar(254)");
                b.Property<string>("Department").HasMaxLength(100).HasColumnType("nvarchar(100)");
                b.Property<bool>("IsActive").HasColumnType("bit");
                b.Property<bool>("AllowsFinancialReports").HasColumnType("bit");
                b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("datetimeoffset");
                b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("datetimeoffset");
                b.HasKey("Id");
                b.HasIndex("TenantId", "NormalizedEmail").IsUnique();
                b.ToTable("Recipients", "reports");
            });
            modelBuilder.Entity("CrateSync.Platform.Reports.Infrastructure.Persistence.ReportEmailPreference", b =>
            {
                b.Property<Guid>("TenantId").ValueGeneratedNever().HasColumnType("uniqueidentifier");
                b.Property<bool>("Enabled").HasColumnType("bit");
                b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("datetimeoffset");
                b.HasKey("TenantId");
                b.ToTable("EmailPreferences", "reports");
            });
            modelBuilder.Entity("CrateSync.Platform.Reports.Infrastructure.Persistence.ReportSchedule", b =>
            {
                b.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uniqueidentifier");
                b.Property<Guid>("TenantId").HasColumnType("uniqueidentifier");
                b.Property<Guid>("RecipientId").HasColumnType("uniqueidentifier");
                b.Property<string>("ReportId").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
                b.Property<int>("LocalMinute").HasColumnType("int");
                b.Property<bool>("Enabled").HasColumnType("bit");
                b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("datetimeoffset");
                b.HasKey("Id");
                b.HasIndex("TenantId", "Enabled");
                b.ToTable("Schedules", "reports");
            });
            modelBuilder.Entity("CrateSync.Platform.Reports.Infrastructure.Persistence.ReportDelivery", b =>
            {
                b.Property<Guid>("ScheduleId").HasColumnType("uniqueidentifier");
                b.Property<DateOnly>("LocalDate").HasColumnType("date");
                b.Property<Guid>("TenantId").HasColumnType("uniqueidentifier");
                b.Property<string>("Status").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
                b.Property<DateTimeOffset>("StartedAtUtc").HasColumnType("datetimeoffset");
                b.Property<DateTimeOffset?>("CompletedAtUtc").HasColumnType("datetimeoffset");
                b.HasKey("ScheduleId", "LocalDate");
                b.HasIndex("TenantId", "LocalDate");
                b.ToTable("Deliveries", "reports");
            });
    }
}
