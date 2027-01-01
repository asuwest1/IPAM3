using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace IPAM3.Security;

/// <summary>The "AccessControl" configuration section.</summary>
public class AccessControlOptions
{
    public const string SectionName = "AccessControl";

    public GroupOptions Groups { get; set; } = new();
    public SuperAdminOptions SuperAdmin { get; set; } = new();

    /// <summary>
    /// Active Directory groups, as DOMAIN\Group or a SID. A blank group grants nothing.
    /// Used until groups are saved from the Access screen; see <see cref="AccessGroupStore"/>.
    /// </summary>
    public class GroupOptions
    {
        public string Admin { get; set; } = string.Empty;
        public string Editor { get; set; } = string.Empty;
        public string Viewer { get; set; } = string.Empty;
    }

    /// <summary>The one local account. It cannot sign in until PasswordHash is set.</summary>
    public class SuperAdminOptions
    {
        public string UserName { get; set; } = "superadmin";
        public string PasswordHash { get; set; } = string.Empty;

        public bool IsEnabled =>
            !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrWhiteSpace(PasswordHash);
    }
}

/// <summary>Stops the app at startup when a setting could never work, or could match the wrong group.</summary>
public class AccessControlOptionsValidator : IValidateOptions<AccessControlOptions>
{
    private static readonly Regex GroupFormat = new(@"^([^\\]+\\[^\\]+|S-1-[0-9-]+)$", RegexOptions.IgnoreCase);

    public static bool IsGroupFormat(string group) => GroupFormat.IsMatch(group);

    public ValidateOptionsResult Validate(string? name, AccessControlOptions options)
    {
        var errors = new List<string>();

        foreach (var (role, group) in new[]
        {
            (Roles.Admin, options.Groups.Admin),
            (Roles.Editor, options.Groups.Editor),
            (Roles.Viewer, options.Groups.Viewer)
        })
        {
            // An unqualified name could resolve to a local group on the server.
            if (!string.IsNullOrWhiteSpace(group) && !IsGroupFormat(group))
                errors.Add($"AccessControl:Groups:{role} must be written as DOMAIN\\Group or as a SID.");
        }

        var hash = options.SuperAdmin.PasswordHash;
        if (!string.IsNullOrWhiteSpace(hash) && !SuperAdminAuthenticator.IsPasswordHash(hash))
            errors.Add("AccessControl:SuperAdmin:PasswordHash is not a valid hash. " +
                "Create one with: IPAM3 hash-password");

        return errors.Count > 0 ? ValidateOptionsResult.Fail(errors) : ValidateOptionsResult.Success;
    }
}
