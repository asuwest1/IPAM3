using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using IPAM3.Models;
using IPAM3.Security;

namespace IPAM3.Controllers;

/// <summary>Sign-in for the local super admin. Domain users are signed in by Windows.</summary>
public class AccountController : Controller
{
    private readonly SuperAdminAuthenticator _superAdmin;
    private readonly ILogger<AccountController> _logger;

    public AccountController(SuperAdminAuthenticator superAdmin, ILogger<AccountController> logger)
    {
        _superAdmin = superAdmin;
        _logger = logger;
    }

    [AllowAnonymous]
    public IActionResult Login(string? returnUrl)
    {
        if (User.HasClaim(Roles.ClaimType, Roles.SuperAdmin))
            return RedirectAfterLogin(returnUrl);

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var client = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var result = _superAdmin.Check(model.UserName, model.Password, client);
        if (result != SuperAdminSignIn.Success)
        {
            _logger.LogWarning("Super admin sign-in from {Client}: {Result}", client, result);
            ModelState.AddModelError(string.Empty, result == SuperAdminSignIn.LockedOut
                ? "Too many failed attempts. Try again in 15 minutes."
                : "The user name or password is incorrect.");
            return View(model);
        }

        _logger.LogInformation("Super admin signed in from {Client}", client);
        await HttpContext.SignInAsync(AuthSchemes.SuperAdmin, _superAdmin.CreatePrincipal());
        return RedirectAfterLogin(model.ReturnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(AuthSchemes.SuperAdmin);
        return RedirectToAction(nameof(Login));
    }

    private IActionResult RedirectAfterLogin(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl!) : RedirectToAction("Index", "Home");
}
