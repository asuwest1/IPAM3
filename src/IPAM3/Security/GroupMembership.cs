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
    private readonly LastKnownCache<SecurityIdentifier> _sids;
    private readonly ILogger<WindowsGroupMembership> _logger;

    public WindowsGroupMembership(ILogger<WindowsGroupMembership> logger)
    {
        _logger = logger;
        _sids = new LastKnownCache<SecurityIdentifier>(Resolve);
    }

    public bool IsMember(ClaimsPrincipal user, string group)
    {
        if (user.Identity is not WindowsIdentity { IsAuthenticated: true } identity)
            return false;

        var sid = _sids.Get(group);
        return sid != null && new WindowsPrincipal(identity).IsInRole(sid);
    }

    public bool GroupExists(string group)
    {
        // Translating a SID back to a name proves that it exists; a name is proved by its SID.
        // Not from the cache, so saving the Access screen picks up a recreated group at once.
        var sid = _sids.Refresh(group);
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
        try
        {
            return group.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase)
                ? new SecurityIdentifier(group)
                : (SecurityIdentifier)new NTAccount(group).Translate(typeof(SecurityIdentifier));
        }
        catch (Exception ex) when (ex is IdentityNotMappedException or SystemException)
        {
            _logger.LogError(ex, "Cannot resolve the security group '{Group}'. " +
                "It grants no access unless it was resolved earlier.", group);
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
