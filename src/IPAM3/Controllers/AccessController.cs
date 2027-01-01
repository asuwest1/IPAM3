using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using IPAM3.Models;
using IPAM3.Security;

namespace IPAM3.Controllers;

/// <summary>Shows which security group grants each role, and lets admins change them.</summary>
public class AccessController : Controller
{
    private readonly AccessGroupStore _store;
    private readonly IGroupMembership _membership;
    private readonly ILogger<AccessController> _logger;

    public AccessController(AccessGroupStore store, IGroupMembership membership, ILogger<AccessController> logger)
    {
        _store = store;
        _membership = membership;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var groups = await _store.GetAsync();
        return View(new AccessViewModel { Admin = groups.Admin, Editor = groups.Editor, Viewer = groups.Viewer });
    }

    [Authorize(Policy = Policies.ManageAccess)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(AccessViewModel model)
    {
        var groups = new AccessGroups(Clean(model.Admin), Clean(model.Editor), Clean(model.Viewer),
            DateTime.UtcNow, User.Identity?.Name);

        CheckGroup(nameof(model.Admin), groups.Admin);
        CheckGroup(nameof(model.Editor), groups.Editor);
        CheckGroup(nameof(model.Viewer), groups.Viewer);

        // The super admin never depends on a group. Anyone else could lock themselves out.
        if (ModelState.IsValid && !User.HasClaim(Roles.ClaimType, Roles.SuperAdmin) &&
            (groups.Admin.Length == 0 || !_membership.IsMember(User, groups.Admin)))
            ModelState.AddModelError(nameof(model.Admin),
                "You are not in this group, so you would lose your own admin access. " +
                "Use a group you belong to, or sign in as the super admin.");

        if (!ModelState.IsValid)
            return View(model);

        var old = await _store.GetAsync();
        await _store.SaveAsync(groups);
        _logger.LogWarning("Access groups changed by {User}. Admin: '{OldAdmin}' to '{Admin}'. " +
            "Editor: '{OldEditor}' to '{Editor}'. Viewer: '{OldViewer}' to '{Viewer}'.",
            groups.UpdatedBy, old.Admin, groups.Admin, old.Editor, groups.Editor, old.Viewer, groups.Viewer);

        TempData["Success"] = "Access groups saved.";
        return RedirectToAction(nameof(Index));
    }

    private static string Clean(string? group) => group?.Trim() ?? string.Empty;

    private void CheckGroup(string field, string group)
    {
        if (group.Length == 0)
            return;

        if (!AccessControlOptionsValidator.IsGroupFormat(group))
            ModelState.AddModelError(field, "Write the group as DOMAIN\\Group or as a SID.");
        else if (!_membership.GroupExists(group))
            ModelState.AddModelError(field, "This group was not found in Active Directory.");
    }
}
