using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Domain.Auditing;

namespace EmployeeManagement.Infrastructure.Persistence.Interceptors;

/// <summary>Per-request audit state read by <see cref="AuditTrailInterceptor"/>. Registered as scoped.</summary>
internal sealed class AuditScope : IAuditScope
{
    private readonly List<PendingAuditEntry> _pending = [];
    private int _suppressDepth;

    public AuditAction? ActionOverride { get; private set; }

    public bool IsSuppressed => _suppressDepth > 0;

    public IDisposable OverrideAction(AuditAction action)
    {
        var previous = ActionOverride;
        ActionOverride = action;
        return new Restorer(() => ActionOverride = previous);
    }

    public IDisposable Suppress()
    {
        _suppressDepth++;
        return new Restorer(() => _suppressDepth--);
    }

    public void Record(
        AuditAction action,
        string entityName,
        string entityId,
        IReadOnlyDictionary<string, object?>? oldValues = null,
        IReadOnlyDictionary<string, object?>? newValues = null) =>
        _pending.Add(new PendingAuditEntry(action, entityName, entityId, oldValues, newValues));

    /// <summary>Returns and clears the queued explicit entries.</summary>
    public IReadOnlyList<PendingAuditEntry> TakePending()
    {
        var entries = _pending.ToArray();
        _pending.Clear();
        return entries;
    }

    /// <summary>A copy of the queued entries, for <see cref="RestorePending"/> when a transaction attempt is undone.</summary>
    public IReadOnlyList<PendingAuditEntry> PeekPending() => _pending.ToArray();

    /// <summary>Replaces the queue with an earlier copy, so a retried transaction neither loses nor repeats entries.</summary>
    public void RestorePending(IEnumerable<PendingAuditEntry> entries)
    {
        _pending.Clear();
        _pending.AddRange(entries);
    }

    private sealed class Restorer(Action restore) : IDisposable
    {
        private Action? _restore = restore;

        public void Dispose() => Interlocked.Exchange(ref _restore, null)?.Invoke();
    }
}

internal sealed record PendingAuditEntry(
    AuditAction Action,
    string EntityName,
    string EntityId,
    IReadOnlyDictionary<string, object?>? OldValues,
    IReadOnlyDictionary<string, object?>? NewValues);
