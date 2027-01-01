# Developer reference

## Architecture

A single ASP.NET Core MVC project with server-rendered Razor views. Controllers use the EF Core context directly; the only service is the importer.

```mermaid
flowchart LR
    B[Browser] --> C[MVC controllers]
    C --> V[Razor views]
    C --> D[IpamDbContext]
    C --> S[RvToolsImportService]
    S --> E[EPPlus: reads .xlsx]
    S --> D
    D --> Q[(SQL Server)]
```

| Path under `src/IPAM3` | Contents |
|---|---|
| `Program.cs` | Service registration, middleware, migration on start |
| `Controllers/` | `Home`, `Vlans`, `IpAddresses`, `Import`, `Access`, `Account` |
| `Security/` | Sign-in, group-to-role mapping, policies |
| `Services/RvToolsImportService.cs` | Workbook parsing and import rules |
| `Models/` | Entities, view models, and `IpUtility` (CIDR arithmetic) |
| `Data/` | `IpamDbContext` and migrations |
| `Views/`, `wwwroot/` | Razor views and CSS |

## Routes

Default pattern: `{controller=Home}/{action=Index}/{id?}`. Responses are HTML; there is no JSON API. Every POST requires an anti-forgery token.

| Method | Route | Parameters | Purpose |
|---|---|---|---|
| GET | `/` | | Dashboard |
| GET | `/Vlans` | | List VLANs |
| GET, POST | `/Vlans/Create` | `Name`, `Cidr`, `Description`, `Tags` | Create |
| GET | `/Vlans/Details/{id}` | `status`, `search`, `page` | Address list |
| GET, POST | `/Vlans/Edit/{id}` | As Create, plus `Id` | Edit |
| POST | `/Vlans/Delete/{id}` | | Delete, with its IPs and tags |
| GET | `/IpAddresses` | `search`, `status`, `page` | List recorded IPs |
| GET | `/IpAddresses/Assign` | `address`, `vlanId` | Assignment form |
| POST | `/IpAddresses/Assign` | `Address`, `DeviceName`, `Notes`, `VlanId` | Create or overwrite |
| POST | `/IpAddresses/Release/{id}` | `vlanId` | Delete the record |
| GET | `/Import` | | Form and latest 100 log entries |
| POST | `/Import/Upload` | `file` | Run an import |
| GET, POST | `/Access` | `Admin`, `Editor`, `Viewer` | Show or change the access groups |
| GET, POST | `/Account/Login` | `UserName`, `Password`, `ReturnUrl` | Super admin sign-in |
| POST | `/Account/Logout` | | Super admin sign-out |

`status` takes an `IpStatus` name. `VlanId` on assignment only decides where to redirect; the VLAN is worked out from the address.

## Access control

`Security/Policies.cs` maps roles to seven policies: `View`, `Add`, `Edit` (VLANs), `EditAssignments`, `Delete`, `Import` and `ManageAccess`. `View` is the fallback, so a new page needs a role even without an attribute. Put `[Authorize(Policy = ...)]` on anything that changes data; a test fails if a POST action has none. Views hide buttons with `Auth.CanAsync(User, Policies.X)`.

Each request uses the super admin cookie if there is one, and Windows (Negotiate) otherwise. `GroupRoleTransformation` then turns AD group membership into role claims, on every request, so nothing about a domain user is cached in a cookie.

`AccessGroupStore` supplies the groups: the `AccessGroups` rows if there are any, otherwise configuration. It caches them for 30 seconds and clears the cache on save.

Group checks need Windows. Elsewhere the app runs, but only the super admin can sign in.

## Data model

```mermaid
erDiagram
    Vlans ||--o{ IpAddresses : contains
    Vlans ||--o{ VlanTags : has
    Vlans {
        int Id PK
        nvarchar(100) Name
        nvarchar(18) Cidr UK
        nvarchar(500) Description
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    IpAddresses {
        int Id PK
        nvarchar(15) Address UK
        int VlanId FK
        int Status
        nvarchar(255) DeviceName
        nvarchar(500) Notes
        datetime2 LastSeen
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    VlanTags {
        int Id PK
        int VlanId FK
        nvarchar(100) Tag
    }
    ImportLogs {
        int Id PK
        datetime2 Timestamp
        nvarchar(255) FileName
        int Level
        nvarchar(max) Message
        nvarchar(15) IpAddress
        nvarchar(255) DeviceName
    }
    AccessGroups {
        nvarchar(20) Role PK
        nvarchar(300) GroupName
        datetime2 UpdatedAt
        nvarchar(256) UpdatedBy
    }
```

- Both foreign keys cascade on delete. `ImportLogs` and `AccessGroups` have no relationships.
- `(VlanId, Tag)` is unique. `IpAddresses` is also indexed on `(VlanId, Status)` and `ImportLogs` on `Timestamp`.
- `IpAddress.Status`: 0 Available, 1 Assigned, 2 ManuallyAssigned, 3 Reserved.
- `ImportLog.Level`: 0 Info, 1 Warning, 2 Error.

**Available addresses are not stored.** An address with no row is available, and releasing one deletes its row. `Vlans/Details` generates every address in the block and overlays the stored rows. Totals on `Vlan` are computed properties that need `IpAddresses` loaded.

VLAN CIDRs are checked by `IpUtility.GetVlanCidrError` on create, edit and view. It allows prefixes from `/12` (`MinVlanPrefix`) to `/32`, because the details page lists every address.

Addresses are strings with no normalization, so uniqueness and sorting are textual.

## Import logic

`RvToolsImportService.ImportAsync` works in this order:

1. Find the `vInfo` and `vNetwork` sheets and map their header rows.
2. Build a VM-to-DNS-name map from `vInfo`, leaving out `poweredOff` VMs. Suspended VMs are kept.
3. Read `vNetwork`, keeping rows whose address parses and whose VM is in the map.
4. For each row, skip duplicates, match a VLAN, then add, update, or reject it as a manual conflict.
5. Add a summary log entry and save everything in one `SaveChangesAsync` call, so a failure saves nothing.

If steps 1 to 3 find nothing, the method returns early with the reason in `result.Messages`. The controller does not display those messages.

The [user guide](user-guide.md#what-happens-to-each-address) lists the outcome for each case.

## Development

```bash
dotnet build IPAM3.sln
```

The build gives one warning, CS1998 in `LogImport`, which is `async` without awaiting anything.

The `IPAM3` launch profile uses `Development` and ports 7100 (HTTPS) and 5100 (HTTP).

To change the schema, edit the entities, then add a migration:

```bash
dotnet ef migrations add <Name> --project src/IPAM3
```

Leave `sql/001_InitialSchema.sql` alone. It matches the first migration only, and the [recovery steps](deployment.md#recovering-a-script-created-database) rely on that: the app adds later tables itself.

`dotnet test` runs the access control tests, which need no database or domain. The [browser tests](../tests/e2e/README.md) cover the main functions of the whole app and need SQL Server. `IpUtility` and the import rules have no unit tests and are the best places to add some, since most [known issues](known-issues.md) are there.
