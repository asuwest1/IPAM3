using System.Security.Claims;
using System.Security.Principal;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace IPAM3.Security;

/// <summary>Gives domain users their roles from security group membership, on every request.</summary>
public class GroupRoleTransformation : IClaimsTransformation
{
    private const string IdentityType = "IPAM3.Groups";

    private readonly IGroupMembership _membership;
    private readonly AccessControlOptions.GroupOptions _groups;

    public GroupRoleTransformation(IGroupMembership membership, IOptions<AccessControlOptions> options)
    {
        _membership = membership;
        _groups = options.Value.Groups;
    }

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        // This runs more than once per request, so it must not repeat itself.
        if (principal.Identity is not { IsAuthenticated: true } user ||
            user.AuthenticationType == AuthSchemes.SuperAdmin ||
            principal.Identities.Any(i => i.AuthenticationType == IdentityType))
            return Task.FromResult(principal);

        var id = OperatingSystem.IsWindows() && user is WindowsIdentity windows
            ? windows.User?.Value
            : null;

        // Anti-forgery tokens are tied to the NameIdentifier claim. Without one they are tied to
        // all of the user's claims, which can differ between Kerberos and NTLM sign-ins.
        var roles = new ClaimsIdentity(IdentityType);
        roles.AddClaim(new Claim(ClaimTypes.NameIdentifier, id ?? user.Name ?? string.Empty));

        AddRole(Roles.Admin, _groups.Admin);
        AddRole(Roles.Editor, _groups.Editor);
        AddRole(Roles.Viewer, _groups.Viewer);

        return Task.FromResult(new ClaimsPrincipal(principal.Identities.Append(roles)));

        void AddRole(string role, string group)
        {
            if (!string.IsNullOrWhiteSpace(group) && _membership.IsMember(principal, group))
                roles.AddClaim(new Claim(Roles.ClaimType, role));
        }
    }
}
