using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Domain.Employees;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeManagement.Infrastructure.Persistence.Configurations;

internal sealed class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ToTable("AttendanceRecords", table =>
        {
            table.HasCheckConstraint("CK_Attendance_CheckOutAfterCheckIn", "[CheckOutAtUtc] IS NULL OR [CheckOutAtUtc] > [CheckInAtUtc]");
            table.HasCheckConstraint("CK_Attendance_WorkedMinutes", "[WorkedMinutes] IS NULL OR [WorkedMinutes] BETWEEN 0 AND 1440");
            table.HasCheckConstraint(
                "CK_Attendance_CheckOutConsistency",
                "([CheckOutAtUtc] IS NULL AND [WorkedMinutes] IS NULL) OR ([CheckOutAtUtc] IS NOT NULL AND [WorkedMinutes] IS NOT NULL)");
            table.HasCheckConstraint("CK_Attendance_Status", "[Status] IN ('Present','Late')");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasColumnName("AttendanceId");
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.CorrectionReason).HasMaxLength(AttendanceRecord.CorrectionReasonMaxLength);
        builder.Property(a => a.RowVersion).IsRowVersion();

        builder.Ignore(a => a.IsCheckedOut);
        builder.Ignore(a => a.IsCorrected);

        // Exact index name from the spec: one check-in per employee per business date, even under concurrency.
        builder.HasIndex(a => new { a.EmployeeId, a.AttendanceDate }).IsUnique().HasDatabaseName("UX_Attendance_Employee_Date");
        builder.HasIndex(a => a.AttendanceDate)
            .HasDatabaseName("IX_Attendance_AttendanceDate")
            .IncludeProperties(a => new { a.EmployeeId, a.Status, a.WorkedMinutes, a.CheckOutAtUtc });

        // Restrict: employees are only soft-deleted, and their attendance history is kept.
        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}
