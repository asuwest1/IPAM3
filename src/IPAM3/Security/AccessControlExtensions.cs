using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Negotiate;
using Microsoft.Extensions.Options;

namespace IPAM3.Security;

public static class AuthSchemes
{
    /// <summary>Picks one of the two below for each request.</summary>
    public const string Default = "IPAM3";
    public const string SuperAdmin = "SuperAdmin";
    public const string Windows = NegotiateDefaults.AuthenticationScheme;

    public const string SuperAdminCookie = "IPAM3.SuperAdmin";
}

public static class AccessControlExtensions
{
    private const string LoginPath = "/Account/Login";

    public static void AddAccessControl(this WebApplicationBuilder builder)
    {
        var services = builder.Services;

        services.AddOptions<AccessControlOptions>()
            .Bind(builder.Configuration.GetSection(AccessControlOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AccessControlOptions>, AccessControlOptionsValidator>();
        services.AddSingleton<SuperAdminAuthenticator>();
        services.AddSingleton<AccessGroupStore>();
        services.AddTransient<IClaimsTransformation, GroupRoleTransformation>();

        if (OperatingSystem.IsWindows())
            services.AddSingleton<IGroupMembership, WindowsGroupMembership>();
        else
            services.AddSingleton<IGroupMembership, NoGroupMembership>();

        services.AddAuthentication(AuthSchemes.Default)
            .AddPolicyScheme(AuthSchemes.Default, null, options =>
                options.ForwardDefaultSelector = context =>
                    context.Request.Cookies.ContainsKey(AuthSchemes.SuperAdminCookie)
                        ? AuthSchemes.SuperAdmin
                        : AuthSchemes.Windows)
            .AddNegotiate(AuthSchemes.Windows, _ => { })
            .AddCookie(AuthSchemes.SuperAdmin, options =>
            {
                options.Cookie.Name = AuthSchemes.SuperAdminCookie;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
                options.SlidingExpiration = true;
                options.LoginPath = LoginPath;
                options.Events.OnValidatePrincipal = context =>
                {
                    var account = context.HttpContext.RequestServices.GetRequiredService<SuperAdminAuthenticator>();
                    if (!account.IsCurrent(context.Principal))
                        context.RejectPrincipal();
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToLogin = context =>
                {
                    // Drop the expired cookie, or Windows sign-in would never be tried again.
                    context.Options.CookieManager.DeleteCookie(context.HttpContext,
                        AuthSchemes.SuperAdminCookie, context.Options.Cookie.Build(context.HttpContext));
                    context.Response.Redirect(context.RedirectUri);
                    return Task.CompletedTask;
                };
            });

        services.AddAuthorization(Policies.Configure);
    }

    public static void UseAccessControl(this WebApplication app)
    {
        // Reading the settings here stops the app if they are not valid.
        _ = app.Services.GetRequiredService<IOptions<AccessControlOptions>>().Value;

        app.UseStatusCodePages(context => WriteDeniedPage(context.HttpContext));
        app.UseAuthentication();

        // Browsers send Windows credentials on some requests and not others. Ignoring them on the
        // sign-in page keeps its anti-forgery token valid between showing and posting the form.
        app.Use((context, next) =>
        {
            if (context.Request.Path.StartsWithSegments(LoginPath) &&
                !context.User.HasClaim(Roles.ClaimType, Roles.SuperAdmin))
                context.User = new ClaimsPrincipal(new ClaimsIdentity());
            return next(context);
        });

        app.UseAuthorization();
    }

    /// <summary>Logs which ways of signing in are not set up. Needs the database to be ready.</summary>
    public static async Task WarnAboutMissingAccessAsync(this WebApplication app)
    {
        var groups = await app.Services.GetRequiredService<AccessGroupStore>().GetAsync();
        foreach (var (role, group) in new[]
        {
            (Roles.Admin, groups.Admin),
            (Roles.Editor, groups.Editor),
            (Roles.Viewer, groups.Viewer)
        })
        {
            if (string.IsNullOrWhiteSpace(group))
                app.Logger.LogWarning("No {Role} group is set, so no domain user gets that role.", role);
        }
        if (!app.Services.GetRequiredService<SuperAdminAuthenticator>().IsEnabled)
            app.Logger.LogWarning("The super admin account is disabled because it has no password hash.");
    }

    private static Task WriteDeniedPage(HttpContext context)
    {
        var message = context.Response.StatusCode switch
        {
            StatusCodes.Status401Unauthorized => "Sign in with your domain account to use IPAM.",
            StatusCodes.Status403Forbidden => "Your account does not have permission to do this. " +
                "Ask an administrator to check your IPAM security group.",
            _ => null
        };
        if (message == null)
            return Task.CompletedTask;

        var basePath = System.Net.WebUtility.HtmlEncode(context.Request.PathBase.ToUriComponent());
        context.Response.ContentType = "text/html; charset=utf-8";
        return context.Response.WriteAsync($@"<!DOCTYPE html>
<html lang=""en""><head><meta charset=""utf-8""><title>Access denied - IPAM</title>
<style>body{{font-family:system-ui,sans-serif;max-width:36rem;margin:4rem auto;padding:0 1rem}}</style></head>
<body><h1>Access denied</h1><p>{message}</p>
<p><a href=""{basePath}/"">Dashboard</a> | <a href=""{basePath}{LoginPath}"">Super admin sign-in</a></p></body></html>");
    }
}
