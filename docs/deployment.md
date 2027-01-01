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
| `Logging:LogLevel:*` | `Information`; `Warning` for ASP.NET Core | Log detail |
| `AllowedHosts` | `*` | Accepted host names; restrict in production |
| `ASPNETCORE_ENVIRONMENT` | `Production` unless set | `Development` shows detailed error pages |
| `ASPNETCORE_URLS` | `http://localhost:5000` | Listening addresses outside IIS |

Keep passwords out of `appsettings.json`. The default connection string also sets `TrustServerCertificate=True`, which skips checking the server's certificate; remove it where SQL Server has a trusted one.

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
5. Restrict access. The app has no login of its own, so use IIS authentication, a firewall rule, or an authenticating proxy.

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
| Pages have no styling | Browser cannot reach `cdn.jsdelivr.net` | Allow the host, or serve the files locally |
| "Failed to determine the https port for redirect" in the log | No HTTPS address is configured | Harmless on HTTP; add HTTPS for real use |
| Process runs out of memory or is killed | Someone opened a VLAN with a prefix above 32, or a huge block | Restart; delete it from the **VLANs list** without opening it |
| Import, assignment or a VLAN page fails for everyone | A VLAN was edited to an invalid CIDR, such as `999.0.0.0/24` | Correct it from **Edit** in the VLAN list |
| Import fails on one file | `.xls`, damaged or password-protected file, or an IPv6 address in the `IPv4 Address` column | Save as `.xlsx`; remove the IPv6 address |
| A failure shows a blank page | The app's error page does not exist | Check the application log |
