using System.Collections.Concurrent;
using System.Runtime.Versioning;
using System.Security.Claims;
using System.Security.Principal;

namespace IPAM3.Security;

public interface IGroupMembership
{
    bool IsMember(ClaimsPrincipal user, string group);
    bool GroupExists(string group);
}

/// <summary>Checks the user's Windows logon token, which includes nested domain groups.</summary>
[SupportedOSPlatform("windows")]
public class WindowsGroupMembership : IGroupMembership
{
    private readonly ConcurrentDictionary<string, SecurityIdentifier> _sids = new(StringComparer.OrdinalIgnoreCase);
    private readonly ILogger<WindowsGroupMembership> _logger;

    public WindowsGroupMembership(ILogger<WindowsGroupMembership> logger)
    {
        _logger = logger;
    }

    public bool IsMember(ClaimsPrincipal user, string group)
    {
        if (user.Identity is not WindowsIdentity { IsAuthenticated: true } identity)
            return false;

        var sid = Resolve(group);
        return sid != null && new WindowsPrincipal(identity).IsInRole(sid);
    }

    public bool GroupExists(string group)
    {
        // Translating a SID back to a name proves that it exists; a name is proved by its SID.
        var sid = Resolve(group);
        if (sid == null)
            return false;
        try
        {
            sid.Translate(typeof(NTAccount));
            return true;
        }
        catch (Exception ex) when (ex is IdentityNotMappedException or SystemException)
        {
            return false;
        }
    }

    private SecurityIdentifier? Resolve(string group)
    {
        if (_sids.TryGetValue(group, out var known))
            return known;

        try
        {
            var sid = group.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase)
                ? new SecurityIdentifier(group)
                : (SecurityIdentifier)new NTAccount(group).Translate(typeof(SecurityIdentifier));
            return _sids[group] = sid;
        }
        catch (Exception ex) when (ex is IdentityNotMappedException or SystemException)
        {
            // Not cached, so a domain controller outage heals itself. No access meanwhile.
            _logger.LogError(ex, "Cannot resolve the security group '{Group}'; it grants no access.", group);
            return null;
        }
    }
}

/// <summary>Used off Windows, where there are no logon tokens to check. Grants nothing.</summary>
public class NoGroupMembership : IGroupMembership
{
    public bool IsMember(ClaimsPrincipal user, string group) => false;
    public bool GroupExists(string group) => false;
}
