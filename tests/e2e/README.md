# Browser tests

Playwright tests of the app's main functions in a real browser: sign-in, roles, VLANs, IP addresses, import, the dashboard and the Access screen.

## Run them

You need the .NET 6 SDK, Node.js 18 or later, and a SQL Server where the tests may create a database.

```bash
cd tests/e2e
npm install
npx playwright install chromium
```

Set the connection string, then run. In PowerShell:

```powershell
$env:E2E_CONNECTION = "Server=localhost;Database=IPAM3_E2E;Trusted_Connection=True;TrustServerCertificate=True"
npm test
```

In bash, use `export E2E_CONNECTION="..."` instead. `npx playwright test --headed` shows the browser, and `npm run report` opens the last report.

> [!WARNING]
> The database is **deleted at the start of every run**. Its name must end in `_E2E`, or the tests refuse to start.

## How they work

The tests start the real app through `tests/IPAM3.E2E.Host`, which swaps in a stand-in for Windows sign-in and Active Directory. The stand-in trusts a request header for the user's groups, so the host listens only on this machine (port 5199; set `E2E_PORT` to change it). **Never deploy it.** It is not part of the published app.

So these tests check what each role can do, but not Windows sign-in or real group membership. Check those by hand on a domain-joined server.
