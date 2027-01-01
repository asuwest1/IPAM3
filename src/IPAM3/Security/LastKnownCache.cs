using System.Collections.Concurrent;

namespace IPAM3.Security;

/// <summary>
/// Remembers lookups for a few minutes. If a repeat lookup fails, the last known value is kept,
/// so a short outage changes nothing.
/// </summary>
public class LastKnownCache<T> where T : class
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, (T Value, DateTime Expires)> _entries =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<string, T?> _lookup;
    private readonly Func<DateTime> _now;

    /// <param name="lookup">Returns null when it fails.</param>
    public LastKnownCache(Func<string, T?> lookup, Func<DateTime>? now = null)
    {
        _lookup = lookup;
        _now = now ?? (() => DateTime.UtcNow);
    }

    public T? Get(string key)
    {
        var found = _entries.TryGetValue(key, out var entry);
        if (found && entry.Expires > _now())
            return entry.Value;

        if (Refresh(key) is { } fresh)
            return fresh;
        if (!found)
            return null;

        _entries[key] = (entry.Value, _now() + RetryAfter);
        return entry.Value;
    }

    /// <summary>Always looks the key up. Null when that fails, whatever was known before.</summary>
    public T? Refresh(string key)
    {
        var value = _lookup(key);
        if (value != null)
            _entries[key] = (value, _now() + Lifetime);
        return value;
    }
}
