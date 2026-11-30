using EmployeeManagement.Domain.Employees;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeManagement.Infrastructure.Persistence.Configurations;

internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employees", table => table.HasCheckConstraint(
            "CK_Employees_DateOfBirth",
            "[DateOfBirth] >= '1900-01-01' AND [DateOfBirth] <= CAST(SYSUTCDATETIME() AS date)"));

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("EmployeeId");

        // EMP-00001 from a SEQUENCE: safe under concurrency, unlike MAX()+1 (PLAN D-09). Immutable after insert.
        var employeeNumber = builder.Property(e => e.EmployeeNumber)
            .HasMaxLength(Employee.EmployeeNumberMaxLength)
            .IsRequired()
            .HasDefaultValueSql($"CONCAT('EMP-', FORMAT(NEXT VALUE FOR [dbo].[{AppDbContext.EmployeeNumberSequence}], 'D5'))")
            .HasSentinel(string.Empty)
            .ValueGeneratedOnAdd();
        employeeNumber.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);

        builder.Property(e => e.FirstName).HasMaxLength(Employee.NameMaxLength).IsRequired();
        builder.Property(e => e.LastName).HasMaxLength(Employee.NameMaxLength).IsRequired();
        builder.Property(e => e.PhoneNumber).HasMaxLength(Employee.PhoneNumberMaxLength).IsRequired();
        builder.Property(e => e.NationalId).HasMaxLength(Employee.NationalIdMaxLength).IsRequired();
        builder.Property(e => e.SignaturePath).HasMaxLength(Employee.SignaturePathMaxLength);
        builder.Property(e => e.RowVersion).IsRowVersion();

        builder.Ignore(e => e.FullName);
        builder.Ignore(e => e.HasSignature);

        // National IDs of soft-deleted employees stay reserved (PLAN D-07), so the index is not filtered.
        builder.HasIndex(e => e.NationalId).IsUnique().HasDatabaseName("UX_Employees_NationalId");
        builder.HasIndex(e => e.EmployeeNumber).IsUnique().HasDatabaseName("UX_Employees_EmployeeNumber");
        builder.HasIndex(e => new { e.LastName, e.FirstName }).HasDatabaseName("IX_Employees_LastName_FirstName");
        builder.HasIndex(e => new { e.IsDeleted, e.IsActive }).HasDatabaseName("IX_Employees_IsDeleted_IsActive");

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}
