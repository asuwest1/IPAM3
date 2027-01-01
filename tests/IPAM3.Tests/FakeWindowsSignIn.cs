using System.Security.Claims;
using System.Text.Encodings.Web;
using IPAM3.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IPAM3.Tests;

/// <summary>
/// Stands in for Windows sign-in and Active Directory. The X-Groups request header lists the
/// user's groups, and every group in the CORP domain exists. Only test projects contain this.
/// </summary>
public static class FakeWindowsSignIn
{
    public static void Install(IServiceCollection services)
    {
        services.AddSingleton<IGroupMembership, Membership>();
        services.AddTransient<Handler>();
        services.PostConfigure<AuthenticationOptions>(o =>
            o.SchemeMap[AuthSchemes.Windows].HandlerType = typeof(Handler));
    }

    private class Membership : IGroupMembership
    {
        public bool IsMember(ClaimsPrincipal user, string group) => user.HasClaim("test-group", group);
        public bool GroupExists(string group) => group.StartsWith(@"CORP\");
    }

    private class Handler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public Handler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
            UrlEncoder encoder, ISystemClock clock) : base(options, logger, encoder, clock) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Groups", out var groups))
                return Task.FromResult(AuthenticateResult.NoResult());

            var claims = groups.ToString().Split(',').Select(g => new Claim("test-group", g))
                .Append(new Claim(ClaimTypes.Name, @"CORP\someone"));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(
                new ClaimsPrincipal(new ClaimsIdentity(claims, "Negotiate")), Scheme.Name)));
        }
    }
}
