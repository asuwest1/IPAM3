using Microsoft.EntityFrameworkCore;
using IPAM3.Data;
using IPAM3.Security;
using IPAM3.Services;

if (args.Length == 1 && args[0] == "hash-password")
    return SuperAdminAuthenticator.RunHashCommand();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.AddAccessControl();

builder.Services.AddDbContext<IpamDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<RvToolsImportService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAccessControl();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<IpamDbContext>();
    if (db.Database.IsRelational())
        db.Database.Migrate();
}

await app.WarnAboutMissingAccessAsync();

app.Run();
return 0;

// Lets the tests start the app.
public partial class Program { }
