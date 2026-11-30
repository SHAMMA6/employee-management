using EmployeeManagement.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeManagement.Infrastructure.Persistence.Configurations;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasColumnName("AuditLogId").UseIdentityColumn();

        // No foreign key on UserId: audit rows must outlive the users they mention.
        builder.Property(a => a.Action).HasConversion<string>().HasMaxLength(AuditLog.ActionMaxLength).IsRequired();
        builder.Property(a => a.EntityName).HasMaxLength(AuditLog.EntityNameMaxLength).IsRequired();
        builder.Property(a => a.EntityId).HasMaxLength(AuditLog.EntityIdMaxLength).IsRequired();
        builder.Property(a => a.IpAddress).HasMaxLength(AuditLog.IpAddressMaxLength);

        builder.HasIndex(a => a.CreatedAtUtc).HasDatabaseName("IX_AuditLogs_CreatedAtUtc");
        builder.HasIndex(a => new { a.EntityName, a.EntityId }).HasDatabaseName("IX_AuditLogs_EntityName_EntityId");
    }
}
