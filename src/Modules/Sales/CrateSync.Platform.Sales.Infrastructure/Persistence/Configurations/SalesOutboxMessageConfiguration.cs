using CrateSync.Platform.Sales.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CrateSync.Platform.Sales.Infrastructure.Persistence.Configurations;

internal sealed class SalesOutboxMessageConfiguration : IEntityTypeConfiguration<SalesOutboxMessage>
{
    public void Configure(EntityTypeBuilder<SalesOutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages", "sales");
        builder.HasKey(message => message.Id);
        builder.Property(message => message.Id).ValueGeneratedNever();
        builder.Property(message => message.EventType).HasMaxLength(150).IsRequired();
        builder.Property(message => message.Payload).IsRequired();
        builder.Property(message => message.LastError).HasMaxLength(500);
        builder.HasIndex(message => new { message.ProcessedAtUtc, message.NextAttemptAtUtc, message.OccurredAtUtc });
    }
}
