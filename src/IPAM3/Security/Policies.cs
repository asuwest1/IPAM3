using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace IPAM3.Security;

public static class Roles
{
    /// <summary>
    /// A claim type of our own. The standard role check on a Windows user also matches
    /// Windows group names, so a group that happened to be called "Admin" would pass it.
    /// </summary>
    public const string ClaimType = "ipam3:role";

    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string Editor = "Editor";
    public const string Viewer = "Viewer";
}

/// <summary>What a user may do. Each policy lists the roles that have it.</summary>
public static class Policies
{
    public const string View = "View";
    public const string Add = "Add";
    /// <summary>Change VLANs.</summary>
    public const string Edit = "Edit";
    /// <summary>Change recorded IP assignments. Releasing one needs Delete.</summary>
    public const string EditAssignments = "EditAssignments";
    public const string Delete = "Delete";
    public const string Import = "Import";
    /// <summary>Change which security groups grant each role.</summary>
    public const string ManageAccess = "ManageAccess";

    public static void Configure(AuthorizationOptions options)
    {
        Allow(options, View, Roles.SuperAdmin, Roles.Admin, Roles.Editor, Roles.Viewer);
        Allow(options, Add, Roles.SuperAdmin, Roles.Admin, Roles.Editor);
        Allow(options, Edit, Roles.SuperAdmin, Roles.Admin);
        Allow(options, EditAssignments, Roles.SuperAdmin, Roles.Admin, Roles.Editor);
        Allow(options, Delete, Roles.SuperAdmin, Roles.Admin);
        Allow(options, Import, Roles.SuperAdmin, Roles.Admin);
        Allow(options, ManageAccess, Roles.SuperAdmin, Roles.Admin);

        // Anything without its own attribute still needs a role.
        options.FallbackPolicy = options.GetPolicy(View);
        options.DefaultPolicy = options.GetPolicy(View)!;
    }

    private static void Allow(AuthorizationOptions options, string policy, params string[] roles) =>
        options.AddPolicy(policy, p => p.RequireAuthenticatedUser().RequireClaim(Roles.ClaimType, roles));

    public static async Task<bool> CanAsync(this IAuthorizationService auth, ClaimsPrincipal user, string policy) =>
        (await auth.AuthorizeAsync(user, policy)).Succeeded;
}
