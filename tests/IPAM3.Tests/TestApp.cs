using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using IPAM3.Data;
using IPAM3.Models;
using IPAM3.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IPAM3.Tests;

/// <summary>
/// The real app with two stand-ins: an in-memory database, and a fake Windows sign-in where the
/// X-Groups request header lists the signed-in user's groups.
/// </summary>
public class TestApp : WebApplicationFactory<Program>
{
    public const string Password = "correct horse battery";
    private static readonly string Hash = SuperAdminAuthenticator.HashPassword(Password);

    private readonly string _database = Guid.NewGuid().ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string>
        {
            ["AccessControl:Groups:Admin"] = @"CORP\IPAM-Admins",
            ["AccessControl:Groups:Editor"] = @"CORP\IPAM-Editors",
            ["AccessControl:Groups:Viewer"] = @"CORP\IPAM-Viewers",
            ["AccessControl:SuperAdmin:PasswordHash"] = Hash
        }));
        builder.ConfigureTestServices(services =>
        {
            services.Remove(services.Single(d => d.ServiceType == typeof(DbContextOptions<IpamDbContext>)));
            services.AddDbContext<IpamDbContext>(o => o.UseInMemoryDatabase(_database));
            services.AddSingleton<IGroupMembership, FakeMembership>();
            services.AddTransient<FakeWindowsHandler>();
            services.PostConfigure<AuthenticationOptions>(o =>
                o.SchemeMap[AuthSchemes.Windows].HandlerType = typeof(FakeWindowsHandler));
        });
    }

    public HttpClient Client(string? groups)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        if (groups != null)
            client.DefaultRequestHeaders.Add("X-Groups", groups);
        return client;
    }

    public async Task<T> Db<T>(Func<IpamDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<IpamDbContext>());
    }

    /// <summary>Adds VLAN 10.0.0.0/24 with 10.0.0.5 recorded.</summary>
    public Task<(int VlanId, int IpId)> Seed(string cidr = "10.0.0.0/24") => Db(async db =>
    {
        var vlan = new Vlan { Name = "Seeded", Cidr = cidr };
        var ip = new IpAddress { Address = "10.0.0.5", DeviceName = "original", Status = IpStatus.Assigned, Vlan = vlan };
        db.Add(ip);
        await db.SaveChangesAsync();
        return (vlan.Id, ip.Id);
    });

    /// <summary>Posts a form with a token taken from <paramref name="tokenPage"/>.</summary>
    public static async Task<HttpResponseMessage> Post(HttpClient client, string url, string tokenPage,
        params (string Key, string Value)[] fields)
    {
        var html = await client.GetStringAsync(tokenPage);
        var token = Regex.Match(html, "__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        return await client.PostAsync(url, new FormUrlEncodedContent(fields
            .Append(("__RequestVerificationToken", token))
            .Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2))));
    }

    private class FakeMembership : IGroupMembership
    {
        public bool IsMember(ClaimsPrincipal user, string group) => user.HasClaim("test-group", group);
        public bool GroupExists(string group) => group.StartsWith(@"CORP\");
    }

    private class FakeWindowsHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public FakeWindowsHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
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
