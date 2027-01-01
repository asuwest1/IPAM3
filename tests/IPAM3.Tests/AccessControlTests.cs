using System.Net;
using IPAM3.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IPAM3.Tests;

public class AccessControlTests : IDisposable
{
    private const string Admin = @"CORP\IPAM-Admins";
    private const string Editor = @"CORP\IPAM-Editors";
    private const string Viewer = @"CORP\IPAM-Viewers";

    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    [Theory]
    [InlineData(Viewer)]
    [InlineData(Editor)]
    [InlineData(Admin)]
    public async Task Every_group_can_view_every_screen(string group)
    {
        var (vlanId, _) = await _app.Seed();
        var client = _app.Client(group);
        foreach (var url in new[] { "/", "/Vlans", $"/Vlans/Details/{vlanId}", "/IpAddresses", "/Import", "/Access" })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData(@"CORP\Domain Users", HttpStatusCode.Forbidden)]
    [InlineData("Admin,SuperAdmin,IPAM-Admins", HttpStatusCode.Forbidden)]
    public async Task Others_see_nothing(string? groups, HttpStatusCode expected)
    {
        var client = _app.Client(groups);
        foreach (var url in new[] { "/", "/Vlans", "/IpAddresses", "/Import", "/Vlans/Create" })
        {
            var response = await client.GetAsync(url);
            Assert.Equal(expected, response.StatusCode);
            Assert.Contains("Access denied", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData(Viewer, false, false)]
    [InlineData(Editor, true, false)]
    [InlineData(Admin, true, true)]
    public async Task Changes_are_limited_by_group(string group, bool canAdd, bool canChange)
    {
        var client = _app.Client(group);

        foreach (var url in new[] { "/Vlans/Create", "/IpAddresses/Assign" })
        {
            Assert.Equal(canAdd, await IsAllowed(client.GetAsync(url)));
            Assert.Equal(canAdd, await IsAllowed(client.PostAsync(url, null)));
        }

        Assert.Equal(canChange, await IsAllowed(client.GetAsync("/Vlans/Edit/1")));
        foreach (var url in new[] { "/Vlans/Edit/1", "/Vlans/Delete/1", "/IpAddresses/Release/1", "/Import/Upload", "/Access" })
            Assert.Equal(canChange, await IsAllowed(client.PostAsync(url, null)));

        static async Task<bool> IsAllowed(Task<HttpResponseMessage> request) =>
            (await request).StatusCode != HttpStatusCode.Forbidden;
    }

    [Fact]
    public async Task Editor_can_add_and_edit_assignments()
    {
        await _app.Seed();
        var client = _app.Client(Editor);

        await TestApp.Post(client, "/Vlans/Create", "/Vlans/Create", ("Name", "New"), ("Cidr", "10.1.0.0/24"));
        await TestApp.Post(client, "/IpAddresses/Assign", "/Vlans/Create", ("Address", "10.0.0.6"), ("DeviceName", "added"));

        var form = "/IpAddresses/Assign?address=10.0.0.5";
        Assert.Contains("value=\"original\"", await client.GetStringAsync(form));
        await TestApp.Post(client, "/IpAddresses/Assign", form, ("Address", "10.0.0.5"), ("DeviceName", "changed"));

        Assert.Equal(2, await _app.Db(db => db.Vlans.CountAsync()));
        Assert.Equal("added", await Device("10.0.0.6"));
        Assert.Equal("changed", await Device("10.0.0.5"));
    }

    [Fact]
    public async Task Editing_cannot_move_to_another_address()
    {
        var (_, ipId) = await _app.Seed();
        var client = _app.Client(Editor);
        await TestApp.Post(client, "/IpAddresses/Assign", "/Vlans/Create", ("Address", "10.0.0.6"), ("DeviceName", "other"));

        var form = "/IpAddresses/Assign?address=10.0.0.5";
        Assert.Contains("readonly", await client.GetStringAsync(form));
        Assert.DoesNotContain("readonly", await client.GetStringAsync("/IpAddresses/Assign?address=10.0.0.7"));

        foreach (var address in new[] { "10.0.0.6", "10.0.0.7" })
        {
            var response = await TestApp.Post(client, "/IpAddresses/Assign", form,
                ("RecordId", ipId.ToString()), ("Address", address), ("DeviceName", "moved"));
            Assert.Contains("can only change the address it was opened for", await response.Content.ReadAsStringAsync());
        }
        Assert.Equal("original", await Device("10.0.0.5"));
        Assert.Equal("other", await Device("10.0.0.6"));
        Assert.Equal(2, await _app.Db(db => db.IpAddresses.CountAsync()));

        await TestApp.Post(client, "/IpAddresses/Assign", form,
            ("RecordId", ipId.ToString()), ("Address", "10.0.0.5"), ("DeviceName", "changed"));
        Assert.Equal("changed", await Device("10.0.0.5"));
    }

    [Fact]
    public async Task Admin_can_overwrite_release_and_delete()
    {
        var (vlanId, ipId) = await _app.Seed();
        var client = _app.Client(Admin);

        await TestApp.Post(client, "/IpAddresses/Assign", "/Vlans/Create", ("Address", "10.0.0.5"), ("DeviceName", "changed"));
        Assert.Equal("changed", await Device("10.0.0.5"));

        await TestApp.Post(client, $"/IpAddresses/Release/{ipId}", "/Vlans/Create");
        Assert.Equal(0, await _app.Db(db => db.IpAddresses.CountAsync()));

        await TestApp.Post(client, $"/Vlans/Delete/{vlanId}", "/Vlans/Create");
        Assert.Equal(0, await _app.Db(db => db.Vlans.CountAsync()));
    }

    [Fact]
    public async Task Buttons_match_permissions()
    {
        var (vlanId, _) = await _app.Seed();

        async Task<string> Pages(string group)
        {
            var client = _app.Client(group);
            return await client.GetStringAsync("/") + await client.GetStringAsync("/Vlans") +
                await client.GetStringAsync($"/Vlans/Details/{vlanId}") +
                await client.GetStringAsync("/IpAddresses") + await client.GetStringAsync("/Import");
        }

        var viewer = await Pages(Viewer);
        var editor = await Pages(Editor);
        var admin = await Pages(Admin);

        foreach (var link in new[] { "/Vlans/Create", "/IpAddresses/Assign" })
        {
            Assert.DoesNotContain(link, viewer);
            Assert.Contains(link, editor);
            Assert.Contains(link, admin);
        }
        foreach (var link in new[] { "/Vlans/Edit", "/Vlans/Delete", "/IpAddresses/Release", "/Import/Upload" })
        {
            Assert.DoesNotContain(link, viewer);
            Assert.DoesNotContain(link, editor);
            Assert.Contains(link, admin);
        }
    }

    [Fact]
    public async Task Viewer_is_not_sent_to_the_edit_page_for_a_broken_vlan()
    {
        var (vlanId, _) = await _app.Seed(cidr: "broken");
        var response = await _app.Client(Viewer).GetAsync($"/Vlans/Details/{vlanId}");
        Assert.Equal("/Vlans", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Super_admin_signs_in_without_a_domain_account_and_can_sign_out()
    {
        var (vlanId, _) = await _app.Seed();
        var client = _app.Client(null);

        var login = await SignIn(client, TestApp.Password, "/Vlans");
        Assert.Equal("/Vlans", login.Headers.Location?.ToString());
        var cookie = login.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(AuthSchemes.SuperAdminCookie));
        Assert.Contains("secure", cookie);
        Assert.Contains("httponly", cookie);

        await TestApp.Post(client, $"/Vlans/Delete/{vlanId}", "/Vlans");
        Assert.Equal(0, await _app.Db(db => db.Vlans.CountAsync()));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Import")).StatusCode);

        await TestApp.Post(client, "/Account/Logout", "/");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Domain_user_without_a_role_can_still_sign_in_as_super_admin()
    {
        var client = _app.Client(@"CORP\Domain Users");
        await SignIn(client, TestApp.Password);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Admin_can_change_the_groups_and_it_applies_at_once()
    {
        var newcomer = _app.Client(@"CORP\New-Viewers");
        var oldViewer = _app.Client(Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await newcomer.GetAsync("/")).StatusCode);

        var response = await SaveGroups(_app.Client(Admin), Admin, Editor, @" CORP\New-Viewers ");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await newcomer.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await oldViewer.GetAsync("/")).StatusCode);
        Assert.Contains(@"by CORP\someone", await _app.Client(Admin).GetStringAsync("/Access"));
    }

    [Theory]
    [InlineData("IPAM-Admins", Viewer, "Write the group as")]
    [InlineData(Admin, @"OTHER\Missing", "was not found")]
    [InlineData(@"CORP\Someone-Elses-Group", Viewer, "lose your own admin access")]
    [InlineData("", Viewer, "lose your own admin access")]
    public async Task Bad_group_changes_are_refused(string admin, string viewer, string message)
    {
        var client = _app.Client(Admin);
        var response = await SaveGroups(client, admin, Editor, viewer);

        Assert.Contains(message, await response.Content.ReadAsStringAsync());
        Assert.Equal(0, await _app.Db(db => db.AccessGroups.CountAsync()));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Vlans/Create")).StatusCode);
    }

    [Fact]
    public async Task Super_admin_can_set_any_admin_group_and_a_blank_one_grants_nothing()
    {
        var client = _app.Client(null);
        await SignIn(client, TestApp.Password);

        await SaveGroups(client, @"CORP\Other-Admins", "", "");

        Assert.Equal(HttpStatusCode.OK, (await _app.Client(@"CORP\Other-Admins").GetAsync("/Vlans/Create")).StatusCode);
        foreach (var old in new[] { Admin, Editor, Viewer, "blank," })
            Assert.Equal(HttpStatusCode.Forbidden, (await _app.Client(old).GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Sign_in_does_not_redirect_to_other_sites()
    {
        var response = await SignIn(_app.Client(null), TestApp.Password, "https://evil.example/");
        Assert.Equal("/", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Invalid_cookie_is_removed_and_windows_sign_in_works_again()
    {
        var client = _app.Client(Viewer);
        var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Add("Cookie", $"{AuthSchemes.SuperAdminCookie}=forged");

        var response = await client.SendAsync(request);

        Assert.Contains("/Account/Login", response.Headers.Location?.ToString());
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c =>
            c.StartsWith($"{AuthSchemes.SuperAdminCookie}=;") && c.Contains("expires=Thu, 01 Jan 1970"));
    }

    [Fact]
    public async Task Repeated_wrong_passwords_lock_out_even_the_right_one()
    {
        var client = _app.Client(null);
        for (var i = 0; i < SuperAdminAuthenticator.MaxFailures; i++)
            Assert.Contains("incorrect", await (await SignIn(client, "wrong")).Content.ReadAsStringAsync());

        Assert.Contains("Too many failed attempts",
            await (await SignIn(client, TestApp.Password)).Content.ReadAsStringAsync());
    }

    [Fact]
    public void Lockout_is_per_client_and_a_new_password_ends_old_sessions()
    {
        static SuperAdminAuthenticator Create(string password)
        {
            var options = new AccessControlOptions();
            options.SuperAdmin.PasswordHash = password == "" ? "" : SuperAdminAuthenticator.HashPassword(password);
            return new SuperAdminAuthenticator(Options.Create(options));
        }

        var account = Create("first");
        for (var i = 0; i <= SuperAdminAuthenticator.MaxFailures; i++)
            account.Check("superadmin", "wrong", "a");
        Assert.Equal(SuperAdminSignIn.LockedOut, account.Check("superadmin", "first", "a"));
        Assert.Equal(SuperAdminSignIn.Success, account.Check("superadmin", "first", "b"));
        Assert.Equal(SuperAdminSignIn.Failed, account.Check("other", "first", "b"));

        var session = account.CreatePrincipal();
        Assert.True(account.IsCurrent(session));
        Assert.False(Create("second").IsCurrent(session));
        Assert.False(Create("").IsCurrent(session));
        Assert.Equal(SuperAdminSignIn.Failed, Create("").Check("superadmin", "", "a"));
    }

    [Theory]
    [InlineData("", "", true)]
    [InlineData(@"CORP\IPAM-Admins", "", true)]
    [InlineData("S-1-5-21-1-2-3-1100", "", true)]
    [InlineData("IPAM-Admins", "", false)]
    [InlineData("", "plain text password", false)]
    public void Configuration_is_checked(string group, string hash, bool valid)
    {
        var options = new AccessControlOptions();
        options.Groups.Admin = group;
        options.SuperAdmin.PasswordHash = hash;
        Assert.Equal(valid, new AccessControlOptionsValidator().Validate(null, options).Succeeded);
    }

    /// <summary>Fails when someone adds a POST action and forgets to say who may use it.</summary>
    [Fact]
    public void Only_sign_in_is_anonymous_and_every_post_names_a_policy()
    {
        var endpoints = _app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() != null).ToList();
        Assert.NotEmpty(endpoints);

        foreach (var endpoint in endpoints)
        {
            var action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()!;
            var name = $"{action.ControllerName}/{action.ActionName}";

            Assert.True(endpoint.Metadata.GetMetadata<IAllowAnonymous>() != null == (name == "Account/Login"), name);

            var isPost = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("POST") == true;
            if (isPost && action.ControllerName != "Account")
                Assert.True(endpoint.Metadata.GetMetadata<IAuthorizeData>()?.Policy != null, name);
        }
    }

    private Task<string?> Device(string address) =>
        _app.Db(db => db.IpAddresses.Where(ip => ip.Address == address).Select(ip => ip.DeviceName).SingleAsync());

    private static Task<HttpResponseMessage> SaveGroups(HttpClient client, string admin, string editor, string viewer) =>
        TestApp.Post(client, "/Access", "/Access", ("Admin", admin), ("Editor", editor), ("Viewer", viewer));

    private static Task<HttpResponseMessage> SignIn(HttpClient client, string password, string returnUrl = "/") =>
        TestApp.Post(client, "/Account/Login", "/Account/Login",
            ("UserName", "superadmin"), ("Password", password), ("ReturnUrl", returnUrl));
}
