# IPAM3

A web application for tracking IPv4 address usage across VLANs. Define each VLAN by its CIDR block, load VM addresses from RVTools (VMware inventory) exports, and record everything else (firewalls, appliances, physical servers) by hand.

**Stack:** ASP.NET Core MVC (.NET 6), Entity Framework Core 6, Microsoft SQL Server, EPPlus, Bootstrap 5

## What it does

- **Dashboard:** totals, per-VLAN utilization, and recent import activity
- **VLANs:** create, edit, delete and tag VLANs; list every usable address in each one
- **IP addresses:** search, filter, manually assign and release
- **RVTools import:** create and update assignments from an Excel export, without overwriting manual ones

> [!WARNING]
> The app has **no login or access control**. Anyone who can reach it can change or delete data. Run it only on a trusted network, or behind a proxy that authenticates users. See [Known issues](docs/known-issues.md) before deploying.

## Quick start

You need the .NET 6 SDK and a SQL Server instance. The project was checked against SQL Server 2019.

1. Set the connection string. The default in `src/IPAM3/appsettings.json` uses Windows authentication against `localhost`. To override it without editing the file, set an environment variable:

   ```bash
   export ConnectionStrings__DefaultConnection="Server=localhost;Database=IPAM3;User Id=<user>;Password=<password>;TrustServerCertificate=True"
   ```

2. Start the app from the repository root:

   ```bash
   dotnet run --project src/IPAM3
   ```

3. Open <https://localhost:7100> or <http://localhost:5100>.

The app creates the database and its tables on first start. **Do not also run `sql/001_InitialSchema.sql`**: the app will then fail to start. If you already have, see [Recovering a script-created database](docs/deployment.md#recovering-a-script-created-database).

## Documentation

| Document | For |
|---|---|
| [User guide](docs/user-guide.md) | People using the app day to day |
| [Deployment and operations](docs/deployment.md) | Installing, configuring, upgrading and troubleshooting |
| [Developer reference](docs/developer-reference.md) | Code structure, routes, data model, import logic |
| [Known issues](docs/known-issues.md) | Defects and limitations, with workarounds |

## Repository layout

```text
IPAM3.sln
src/IPAM3/        The web application
sql/              Standalone schema script (alternative to EF migrations)
mockups/          Static HTML mockups of each screen, with sample data
docs/             Documentation
```

There are no automated tests and no license file in the repository.
