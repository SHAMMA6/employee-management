using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EmployeeManagement.Infrastructure.Persistence.Interceptors;

/// <summary>Stamps Created/Updated time and user on <see cref="IAuditedEntity"/> rows. Time comes from <see cref="TimeProvider"/>.</summary>
internal sealed class AuditableEntityInterceptor(ICurrentUser currentUser, TimeProvider timeProvider) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Stamp(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Stamp(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var userId = currentUser.UserId ?? SystemUser.Id;

        foreach (var entry in context.ChangeTracker.Entries<IAuditedEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(nameof(IAuditedEntity.CreatedAtUtc)).CurrentValue = nowUtc;
                    entry.Property(nameof(IAuditedEntity.CreatedByUserId)).CurrentValue = userId;
                    break;
                case EntityState.Modified:
                    entry.Property(nameof(IAuditedEntity.UpdatedAtUtc)).CurrentValue = nowUtc;
                    entry.Property(nameof(IAuditedEntity.UpdatedByUserId)).CurrentValue = userId;
                    break;
                default:
                    break;
            }
        }
    }
}
