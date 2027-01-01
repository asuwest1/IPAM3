# Deployment and operations

## Requirements

| Component | Notes |
|---|---|
| .NET 6 | SDK to build; ASP.NET Core 6 runtime to run |
| SQL Server | Checked against SQL Server 2019 |
| IIS (optional) | Needs the ASP.NET Core 6 Hosting Bundle; `web.config` is included |
| Browser internet access | Pages load Bootstrap and its icons from `cdn.jsdelivr.net` |

.NET 6 has been out of support since November 2024. See [Known issues](known-issues.md#platform-and-licensing).

## Configuration

Settings are in `src/IPAM3/appsettings.json`. Environment variables override them; use `__` between levels.

| Setting | Default | Purpose |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | `localhost`, database `IPAM3`, Windows authentication | SQL Server connection |
| `AccessControl:*` | Blank: nobody can sign in | See [Access control](#access-control) |
| `Logging:LogLevel:*` | `Information`; `Warning` for ASP.NET Core | Log detail |
| `AllowedHosts` | `*` | Accepted host names; restrict in production |
| `ASPNETCORE_ENVIRONMENT` | `Production` unless set | `Development` shows detailed error pages |
| `ASPNETCORE_URLS` | `http://localhost:5000` | Listening addresses outside IIS |

Keep passwords out of `appsettings.json`. The default connection string also sets `TrustServerCertificate=True`, which skips checking the server's certificate; remove it where SQL Server has a trusted one.

## Access control

| | Who | View | Add | Edit IP assignments | Edit VLANs | Delete and release | Import | Change access groups |
|---|---|---|---|---|---|---|---|---|
| **Super admin** | One local account, not in the domain | Yes | Yes | Yes | Yes | Yes | Yes | Yes |
| **Admin** | AD security group | Yes | Yes | Yes | Yes | Yes | Yes | Yes |
| **Editor** | AD security group | Yes | Yes | Yes | | | | |
| **Viewer** | AD security group | Yes | | | | | | |

*Add* means creating VLANs and assigning free addresses. Someone in several groups gets the permissions of all of them. Everyone else is refused.

Which group gives which access is set on the **Access** screen. Who is in each group is managed in Active Directory.

### 1. Create the groups

Create three security groups in Active Directory and add users or other groups to them. The names are up to you.

### 2. Create the super admin password

In the published folder, run this and enter a password of at least 14 characters. It prints a hash; the password itself is not stored anywhere.

```powershell
dotnet IPAM3.dll hash-password
```

### 3. Configure the app

Create `appsettings.Production.json` beside `IPAM3.dll`, and keep it when you upgrade. Backslashes must be doubled in JSON.

```json
{
  "AccessControl": {
    "Groups": {
      "Admin": "CORP\\IPAM-Admins",
      "Editor": "CORP\\IPAM-Editors",
      "Viewer": "CORP\\IPAM-Viewers"
    },
    "SuperAdmin": {
      "UserName": "superadmin",
      "PasswordHash": "<hash from step 2>"
    }
  }
}
```

`Groups` is optional. You can leave it out, sign in as the super admin, and set the groups on the **Access** screen instead. Once anyone saves that screen, the saved groups are used and `Groups` in this file is ignored.

Use the domain's short (NetBIOS) name, or give a group's SID instead. Anyone who can write to this file, or to the `AccessGroups` table, controls access, so limit the file to server administrators and give the application pool identity read access only. Restart the app after changing it.

### 4. Turn on Windows authentication

Under IIS, both Windows and anonymous authentication must be on for the site. Anonymous is needed for the super admin sign-in page; the app itself refuses anonymous visitors everywhere else. In an elevated PowerShell, with your own site name:

```powershell
Install-WindowsFeature Web-Windows-Auth
$auth = '/system.webServer/security/authentication'
Set-WebConfigurationProperty -PSPath 'IIS:\' -Location 'IPAM3' -Filter "$auth/windowsAuthentication" -Name enabled -Value $true
Set-WebConfigurationProperty -PSPath 'IIS:\' -Location 'IPAM3' -Filter "$auth/anonymousAuthentication" -Name enabled -Value $true
```

Use HTTPS. Outside Development, the super admin sign-in does not work over plain HTTP. For domain users to be signed in without a prompt, the site must be in their browser's Local intranet zone.

### How it behaves

- **Domain users** are signed in by Windows. Nested groups count. After a group change, a user must sign out of Windows and back in before it takes effect.
- **Access group changes** apply immediately and are logged with the old and new groups. An admin cannot save an Admin group they are not in, so they cannot lock themselves out; the super admin can.
- **The super admin** signs in at `/Account/Login` and is signed out after 30 idle minutes. Five wrong passwords from one address block that address for 15 minutes; restarting the app clears this. Attempts are logged.
- **To change the super admin password,** repeat steps 2 and 3. Existing super admin sessions end. To disable the account, blank the hash.

## Database setup

### Recommended: let the app do it

On every start, the app applies any pending Entity Framework migrations. On first start it creates the database too, so its login needs permission to create databases. Alternatively, create an empty database first and give the login `db_owner` on it.

If the database cannot be reached or migrated, the app exits.

### Alternative: apply migrations yourself

Use this when a DBA has to run schema changes. Generate a script from the repository root:

```bash
dotnet tool install --global dotnet-ef --version 6.0.25
```

```bash
dotnet ef migrations script --idempotent --project src/IPAM3 -o migrate.sql
```

Run `migrate.sql` against an existing, empty `IPAM3` database, using SSMS or `sqlcmd -i migrate.sql`. Do not pipe it into `sqlcmd`: the file starts with a byte-order mark that then causes a syntax error. The script records the migration, so the app starts normally afterwards.

### Do not use `sql/001_InitialSchema.sql` on its own

That script creates the same tables but does not record the migration. On its next start the app tries to create them again and exits with:

```text
There is already an object named 'ImportLogs' in the database.
```

### Recovering a script-created database

Run this **in the IPAM3 database**, then restart the app. It keeps existing data. Use it only if the tables came from `001_InitialSchema.sql`.

```sql
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId]    NVARCHAR(150) NOT NULL CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY,
        [ProductVersion] NVARCHAR(32)  NOT NULL
    );
GO
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = N'20240101000000_InitialCreate')
    INSERT INTO [__EFMigrationsHistory] VALUES (N'20240101000000_InitialCreate', N'6.0.25');
GO
```

The script also names its foreign keys differently from the migration (`FK_IpAddresses_Vlans` rather than `FK_IpAddresses_Vlans_VlanId`). A future migration that alters them would need adjusting for such a database.

## Publish and run

```bash
dotnet publish src/IPAM3/IPAM3.csproj -c Release -o publish
```

To run without IIS:

```bash
cd publish && ASPNETCORE_URLS=http://localhost:5000 dotnet IPAM3.dll
```

### IIS

1. Install the ASP.NET Core 6 Hosting Bundle.
2. Copy the `publish` folder to the server and create a site pointing to it. Set its application pool to **No Managed Code**.
3. Set the connection string. With Windows authentication, give the application pool identity a SQL Server login.
4. Add an HTTPS binding.
5. Set up [access control](#access-control).

These IIS steps follow the included `web.config`, but were not tested while writing this document.

## Operations

**Back up** the SQL Server database; it holds all application data. Take a backup before upgrades, before deleting a VLAN, and before large imports, since none of these can be undone in the app.

**Upgrade** by backing up, stopping the app, replacing the published files while keeping your configuration, and starting it again. Migrations run on start.

**Logs** go to standard output. Under IIS, set `stdoutLogEnabled="true"` in `web.config` temporarily and create the `logs` folder to capture startup failures. Import results are also in the `ImportLogs` table, which the app never trims.

## Troubleshooting

| Symptom | Likely cause | What to do |
|---|---|---|
| Exits at start: "already an object named 'ImportLogs'" | Tables came from the SQL script | [Recover the database](#recovering-a-script-created-database) |
| Exits at start with a connection or login error | Wrong connection string or permissions | Check server, login and database rights |
| Exits at start: "AccessControl:..." | A group has no domain, or the password hash is not valid | Correct the setting the message names |
| "Access denied" for someone in a group | Old Windows sign-in, or a group name that does not resolve | Have them sign out of Windows and back in; look for "Cannot resolve the security group" in the log |
| Every page fails, and the log says to enable Windows Authentication | It is off in IIS | [Turn it on](#4-turn-on-windows-authentication) |
| Nobody can open the super admin sign-in page under IIS | Anonymous authentication is off | [Turn it on](#4-turn-on-windows-authentication) |
| Super admin signs in but returns to "Access denied" | The site is on plain HTTP | Use HTTPS |
| Pages have no styling | Browser cannot reach `cdn.jsdelivr.net` | Allow the host, or serve the files locally |
| "Failed to determine the https port for redirect" in the log | No HTTPS address is configured | Harmless on HTTP; add HTTPS for real use |
| "VLAN cannot be displayed", and the Edit page opens | The VLAN was saved by an earlier version with an unusable CIDR | Correct the CIDR and save |
| Import fails on one file | `.xls`, damaged or password-protected file, or an IPv6 address in the `IPv4 Address` column | Save as `.xlsx`; remove the IPv6 address |
| A failure shows a blank page | The app's error page does not exist | Check the application log |
