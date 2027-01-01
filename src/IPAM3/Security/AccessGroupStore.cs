using IPAM3.Data;
using IPAM3.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IPAM3.Security;

/// <summary>UpdatedAt is null while the groups still come from configuration.</summary>
public record AccessGroups(string Admin, string Editor, string Viewer,
    DateTime? UpdatedAt = null, string? UpdatedBy = null);

/// <summary>
/// The groups in force: those saved from the Access screen or, until someone saves there,
/// those in configuration.
/// </summary>
public class AccessGroupStore
{
    // Saving clears the cache at once. The time limit is for changes made by another server.
    private static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(30);

    private readonly IServiceScopeFactory _scopes;
    private readonly AccessControlOptions.GroupOptions _configured;
    private volatile Cached? _cache;

    private record Cached(AccessGroups Groups, DateTime Expires);

    public AccessGroupStore(IServiceScopeFactory scopes, IOptions<AccessControlOptions> options)
    {
        _scopes = scopes;
        _configured = options.Value.Groups;
    }

    public async Task<AccessGroups> GetAsync()
    {
        if (_cache is { } cached && cached.Expires > DateTime.UtcNow)
            return cached.Groups;

        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IpamDbContext>();
        var saved = await db.AccessGroups.AsNoTracking().ToDictionaryAsync(g => g.Role);

        string Group(string role) => saved.TryGetValue(role, out var g) ? g.GroupName : string.Empty;
        var latest = saved.Values.OrderByDescending(g => g.UpdatedAt).FirstOrDefault();

        var groups = latest == null
            ? new AccessGroups(_configured.Admin, _configured.Editor, _configured.Viewer)
            : new AccessGroups(Group(Roles.Admin), Group(Roles.Editor), Group(Roles.Viewer),
                latest.UpdatedAt, latest.UpdatedBy);

        _cache = new Cached(groups, DateTime.UtcNow + CacheTime);
        return groups;
    }

    public async Task SaveAsync(AccessGroups groups)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IpamDbContext>();
        var saved = await db.AccessGroups.ToDictionaryAsync(g => g.Role);

        foreach (var (role, name) in new[]
        {
            (Roles.Admin, groups.Admin),
            (Roles.Editor, groups.Editor),
            (Roles.Viewer, groups.Viewer)
        })
        {
            if (!saved.TryGetValue(role, out var row))
                db.AccessGroups.Add(row = new AccessGroup { Role = role });
            row.GroupName = name;
            row.UpdatedAt = groups.UpdatedAt ?? DateTime.UtcNow;
            row.UpdatedBy = groups.UpdatedBy;
        }

        await db.SaveChangesAsync();
        _cache = null;
    }
}
