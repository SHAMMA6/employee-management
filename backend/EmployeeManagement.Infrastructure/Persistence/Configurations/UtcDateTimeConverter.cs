using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EmployeeManagement.Infrastructure.Persistence.Configurations;

/// <summary>
/// SQL Server <c>datetime2</c> has no kind. Values are written as they are (the domain only accepts UTC) and read back as
/// <see cref="DateTimeKind.Utc"/>, so they serialize with a trailing <c>Z</c>.
/// </summary>
internal sealed class UtcDateTimeConverter()
    : ValueConverter<DateTime, DateTime>(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
