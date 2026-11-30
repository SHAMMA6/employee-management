namespace EmployeeManagement.Domain.Common;

/// <summary>The actor recorded when there is no signed-in user, e.g. the database seeder.</summary>
public static class SystemUser
{
    public static readonly Guid Id = Guid.Empty;
}
