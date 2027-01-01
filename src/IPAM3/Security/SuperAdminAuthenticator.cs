using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace IPAM3.Security;

public enum SuperAdminSignIn { Success, Failed, LockedOut }

/// <summary>Checks the local super admin's credentials and limits guessing.</summary>
public class SuperAdminAuthenticator
{
    public const int MaxFailures = 5;
    public const int MinPasswordLength = 14;
    public static readonly TimeSpan LockoutPeriod = TimeSpan.FromMinutes(15);

    private const string StampClaim = "ipam3:stamp";
    private const int MaxTrackedClients = 10_000;

    private static readonly PasswordHasher<object> Hasher =
        new(Options.Create(new PasswordHasherOptions { IterationCount = 600_000 }));
    private static readonly object HashUser = new();

    private readonly ConcurrentDictionary<string, (int Count, DateTime Expires)> _failures = new();
    private readonly AccessControlOptions.SuperAdminOptions _options;

    public SuperAdminAuthenticator(IOptions<AccessControlOptions> options)
    {
        _options = options.Value.SuperAdmin;
    }

    public bool IsEnabled => _options.IsEnabled;

    /// <param name="client">Who is trying. Lockout is per client, so one cannot lock out the others.</param>
    public SuperAdminSignIn Check(string userName, string password, string client)
    {
        if (!IsEnabled)
            return SuperAdminSignIn.Failed;

        // Count the attempt before the slow check, so parallel guesses cannot slip past the limit.
        var now = DateTime.UtcNow;
        if (_failures.Count >= MaxTrackedClients)
            foreach (var old in _failures.Where(f => f.Value.Expires <= now))
                _failures.TryRemove(old);

        var attempt = _failures.AddOrUpdate(client,
            _ => (1, now + LockoutPeriod),
            (_, f) => f.Expires <= now ? (1, now + LockoutPeriod) : (f.Count + 1, f.Expires));
        if (attempt.Count > MaxFailures)
            return SuperAdminSignIn.LockedOut;

        // Always check the password, so response time does not reveal the user name.
        var passwordOk = Hasher.VerifyHashedPassword(HashUser, _options.PasswordHash, password)
            != PasswordVerificationResult.Failed;
        if (!passwordOk || !string.Equals(userName.Trim(), _options.UserName, StringComparison.OrdinalIgnoreCase))
            return SuperAdminSignIn.Failed;

        _failures.TryRemove(client, out _);
        return SuperAdminSignIn.Success;
    }

    public ClaimsPrincipal CreatePrincipal() => new(new ClaimsIdentity(new[]
    {
        new Claim(ClaimTypes.NameIdentifier, "superadmin"),
        new Claim(ClaimTypes.Name, _options.UserName),
        new Claim(Roles.ClaimType, Roles.SuperAdmin),
        new Claim(StampClaim, Stamp())
    }, AuthSchemes.SuperAdmin));

    /// <summary>False once the account is disabled or its name or password has changed.</summary>
    public bool IsCurrent(ClaimsPrincipal? principal) =>
        IsEnabled && principal?.FindFirstValue(StampClaim) == Stamp();

    private string Stamp() => Convert.ToBase64String(
        SHA256.HashData(Encoding.UTF8.GetBytes(_options.UserName + "\n" + _options.PasswordHash)));

    public static string HashPassword(string password) => Hasher.HashPassword(HashUser, password);

    public static bool IsPasswordHash(string value)
    {
        try
        {
            // 1 format byte, 12 header bytes, 16 salt bytes, 32 key bytes
            var bytes = Convert.FromBase64String(value);
            return bytes.Length >= 61 && bytes[0] == 1;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>The "hash-password" command. Prints the hash to put in configuration.</summary>
    public static int RunHashCommand()
    {
        string password;
        if (Console.IsInputRedirected)
        {
            password = Console.ReadLine() ?? string.Empty;
        }
        else
        {
            password = ReadHidden("Password: ");
            if (password != ReadHidden("Repeat password: "))
            {
                Console.Error.WriteLine("The passwords do not match.");
                return 1;
            }
        }

        if (password.Length < MinPasswordLength)
        {
            Console.Error.WriteLine($"Use at least {MinPasswordLength} characters.");
            return 1;
        }

        Console.WriteLine(HashPassword(password));
        return 0;
    }

    private static string ReadHidden(string prompt)
    {
        Console.Error.Write(prompt);
        var text = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
                break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (text.Length > 0) text.Length--;
            }
            else if (!char.IsControl(key.KeyChar))
            {
                text.Append(key.KeyChar);
            }
        }
        Console.Error.WriteLine();
        return text.ToString();
    }
}
