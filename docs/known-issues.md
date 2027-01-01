# Known issues

Found by reading the code and running the app (.NET 6, SQL Server 2019) while preparing this documentation. Nothing here has been fixed. **Seen** means the behavior was reproduced; **Code** means it was identified by reading only.

## High impact

| Issue | Basis | Workaround or fix |
|---|---|---|
| **No authentication or authorization.** Anyone who can reach the app can change or delete data. | Code | Restrict network access or use an authenticating proxy |
| **A prefix above 32 can crash the app.** `10.9.0.0/33` is accepted. Opening it tries to list about 2 billion addresses; the process used 15 GB and was killed. The mask shift in `IpUtility.GetSubnetMaskBytes` wraps, giving the block `0.0.0.0/1`, so the VLAN can also capture unrelated addresses. | Seen | Delete it from the VLAN list without opening it. Fix: limit the prefix to 0–32 |
| **Editing a VLAN to an invalid CIDR breaks other features.** Create rejects `999.0.0.0/24`, but Edit saves it. That VLAN's page then fails, as do assigning a new address and importing. | Seen | Correct the CIDR from Edit. Fix: validate on Edit too |
| **The SQL script stops the app from starting.** | Seen | [Recovery steps](deployment.md#recovering-a-script-created-database) |

## Import

| Issue | Basis | Workaround or fix |
|---|---|---|
| Missing tabs or columns are reported as "Import successful" with zero counts, and nothing is logged | Seen | Treat all zeros as a failure. Fix: display `result.Messages` |
| An IPv6 address in the `IPv4 Address` column fails the whole import, because it is too long for the log table | Seen | Remove it. Fix: accept IPv4 only |
| `.xls` is offered but cannot be read | Seen with an invalid `.xls`; EPPlus supports only Open XML files | Save as `.xlsx` |
| Addresses no longer in RVTools stay Assigned. The code loads them as "potentially stale" but never uses the list. | Seen | Check Last Seen and release by hand |
| A blank DNS name gives a blank device name; the intended fallback to the VM name never applies | Seen | Fix: test for empty text, not only null |
| Cells with several addresses are ignored without a message | Seen | Assign those by hand |

## VLANs and addresses

| Issue | Basis | Workaround or fix |
|---|---|---|
| Large blocks are built in memory and every page link is drawn. A `/12` page is 3.6 MB; `/0` fails. | Seen | Use smaller blocks |
| Overlapping blocks and host addresses (`10.0.1.5/24`) are accepted | Seen | Check before adding |
| Changing a CIDR leaves old assignments attached and counted, but hidden on the VLAN page | Seen | Release them from IP Addresses |
| A repeated tag causes an error after the VLAN has been saved without its tags | Seen | Add the tags again with Edit |
| `10.0.1.051` and network addresses such as `10.0.1.0` can be assigned | Seen | Enter addresses carefully |
| Manual assignment overwrites an existing record without confirmation | Code | Search for the address first |
| Addresses sort as text | Code | |
| `Reserved` exists, but no screen can set it | Code | |
| Manual changes and deletions leave no audit trail | Code | Rely on database backups |

## Platform and licensing

| Issue | Basis | Workaround or fix |
|---|---|---|
| .NET 6 stopped receiving security updates in November 2024 | Microsoft support policy | Upgrade to a supported release |
| Six indirect packages have published advisories, four rated High: `Microsoft.Data.SqlClient` 2.1.4, `Microsoft.Extensions.Caching.Memory` 6.0.1, `System.Formats.Asn1` 6.0.0 and `System.Text.Json` 6.0.0 | `dotnet list package --vulnerable --include-transitive`, 2027-01-01 | Update packages with the framework upgrade |
| EPPlus is set to its **NonCommercial** license. Commercial use needs a paid license. | Code | Confirm your use qualifies, buy a license, or replace the library |
| `/Home/Error`, the production error page, does not exist, so failures show a blank page | Seen | Check the logs. Fix: add the action and view |
| Bootstrap loads from a public CDN, so pages are unstyled on isolated networks | Code | Serve the files locally |
