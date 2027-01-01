using System.Diagnostics;
using IPAM3.Data;
using IPAM3.Security;
using IPAM3.Tests;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace IPAM3.E2E;

/// <summary>
/// Runs the real app for the browser tests, with a stand-in for Windows sign-in.
/// Anyone who can reach it can claim any group, so it listens on this machine only.
/// </summary>
public static class Host
{
    public static int Main()
    {
        var connection = Environment.GetEnvironmentVariable("E2E_CONNECTION");
        if (string.IsNullOrWhiteSpace(connection))
            return Fail("Set E2E_CONNECTION to a SQL Server connection string.");

        // The database is deleted on every run, so never accept one that could be real.
        var database = new SqlConnectionStringBuilder(connection).InitialCatalog;
        if (!database.EndsWith("_E2E", StringComparison.OrdinalIgnoreCase))
            return Fail($"The database name must end in _E2E, because it is deleted first. It is '{database}'.");

        using (var db = new IpamDbContext(new DbContextOptionsBuilder<IpamDbContext>().UseSqlServer(connection).Options))
            db.Database.EnsureDeleted();

        // The same hook that WebApplicationFactory uses: it runs after the app registers its services.
        DiagnosticListener.AllListeners.Subscribe(new Observer<DiagnosticListener>(listener =>
        {
            if (listener.Name == "Microsoft.Extensions.Hosting")
                listener.Subscribe(new Observer<KeyValuePair<string, object?>>(e =>
                {
                    if (e.Key == "HostBuilding")
                        ((IHostBuilder)e.Value!).ConfigureServices(FakeWindowsSignIn.Install);
                }));
        }));

        var password = Environment.GetEnvironmentVariable("E2E_PASSWORD") ?? "";
        var port = Environment.GetEnvironmentVariable("E2E_PORT") ?? "5199";
        var args = new[]
        {
            "--applicationName=IPAM3",
            "--environment=Development",
            $"--contentRoot={Environment.GetEnvironmentVariable("E2E_CONTENT_ROOT")}",
            $"--urls=http://127.0.0.1:{port}",
            $"--ConnectionStrings:DefaultConnection={connection}",
            @"--AccessControl:Groups:Admin=CORP\IPAM-Admins",
            @"--AccessControl:Groups:Editor=CORP\IPAM-Editors",
            @"--AccessControl:Groups:Viewer=CORP\IPAM-Viewers",
            $"--AccessControl:SuperAdmin:PasswordHash={SuperAdminAuthenticator.HashPassword(password)}"
        };
        return typeof(IpamDbContext).Assembly.EntryPoint!.Invoke(null, new object[] { args }) as int? ?? 0;
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        return 1;
    }

    private class Observer<T> : IObserver<T>
    {
        private readonly Action<T> _next;
        public Observer(Action<T> next) => _next = next;
        public void OnNext(T value) => _next(value);
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }
}
