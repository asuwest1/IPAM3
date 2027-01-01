# User guide

The navigation bar has five sections: **Dashboard**, **VLANs**, **IP Addresses**, **Import** and **Access**. To see the screens with sample data, open the files in [`mockups/`](../mockups) in a browser. They are illustrations, so small details differ from the running app.

## Signing in and permissions

You are signed in with your Windows account. What you can do depends on your security group:

| Group | Can do |
|---|---|
| Viewer | See every screen |
| Editor | The same, and add VLANs, and assign and edit IP addresses |
| Admin | Everything, including editing and deleting VLANs, releasing addresses, importing, and changing the access groups |

Buttons you cannot use are hidden. If you see **Access denied**, ask an administrator to check your group; after a change, sign out of Windows and back in.

### Change the access groups

Admins can choose **Access** to set which Active Directory security group gives each level of access. Others can see this screen but not change it.

Enter each group as `DOMAIN\Group`, then choose **Save**. The change applies immediately. Leaving a group blank gives nobody that access. You cannot save an Admin group that you are not in; the super admin can.

To add or remove people, change the group's members in Active Directory.

## Typical first use

1. [Add your VLANs](#add-a-vlan).
2. [Import an RVTools export](#import-from-rvtools) to fill in VM addresses.
3. [Assign addresses by hand](#assign-an-address-by-hand) for anything that is not a VM.

Add VLANs first: an address that falls outside every VLAN is skipped during import and rejected during manual assignment.

## Address statuses

| Status | Meaning |
|---|---|
| Available | Nothing is recorded for this address |
| Assigned | Recorded by an RVTools import |
| ManuallyAssigned | Entered by a person; imports never change it |
| Reserved | Defined in the database, but no screen can set it |

## Dashboard

The cards show total VLANs, total usable IPs, available IPs, and assigned IPs (imported plus manual).

The VLAN table shows utilization for each VLAN. The bar is green up to 50%, yellow above 50%, and red above 80%. **Recent Activity** lists the 20 latest import log entries; manual changes do not appear there.

## VLANs

### Add a VLAN

Choose **VLANs**, then **Add VLAN**.

| Field | Rules |
|---|---|
| VLAN Name | Required, up to 100 characters |
| CIDR | Required, such as `10.0.1.0/24`; prefix from `/12` to `/32`; the exact text must not already be in use |
| Description | Optional, up to 500 characters |
| Tags | Optional, separated by commas, up to 100 characters each |

Check these yourself, because the app does not:

- **Prefer blocks of `/16` or smaller.** Larger ones are allowed, but their pages are slow to load.
- **Enter the network address** (`10.0.1.0/24`, not `10.0.1.5/24`).
- **Avoid overlapping blocks.** An address that fits two VLANs goes to whichever one the database returns first.
- **Do not repeat a tag.** `web, web` causes an error, although the VLAN itself is still created.

### View a VLAN

Select a VLAN's name. The page lists every usable address, 50 per page. Network and broadcast addresses are left out, except for `/31` and `/32` blocks. Filter by status, or search by part of an address or device name.

### Edit a VLAN

Choose **Edit** in the VLAN list or on the details page. Tags are replaced by whatever is in the box.

> [!CAUTION]
> Changing the CIDR does not move or remove existing assignments. Those outside the new block disappear from the VLAN's address list but still count as used. Release them from **IP Addresses**.

### Delete a VLAN

Choose **Delete** in the VLAN list and confirm. This also permanently deletes all of its IP assignments and tags.

## IP addresses

This page lists recorded addresses only. To find a free one, open a VLAN and filter by **Available**.

Addresses sort as text, so `10.0.1.10` comes before `10.0.1.2`.

### Assign an address by hand

1. Choose **Assign** beside a free address in a VLAN, or **Manual Assign** on the IP Addresses page.
2. Enter the address (if not filled in), the device name, and any notes.
3. Choose **Assign IP**.

The app picks the VLAN from the address. Write addresses without leading zeros: `10.0.1.051` is stored as a separate entry from `10.0.1.51`.

> [!CAUTION]
> Typing in an address that is already recorded, instead of choosing **Edit**, **overwrites** its device name and notes without asking, and makes it manual.

### Change an assignment

Choose **Edit** beside the address, change the device name or notes, and choose **Assign IP**. This makes the assignment manual, so imports no longer update it. The address itself cannot be changed: assign the new one, and ask an admin to release the old one. To hand an address back to RVTools, release it and run the next import.

### Release an address

Choose **Release** and confirm. The record is deleted, including its notes, and no history is kept. If RVTools still reports the address, the next import adds it again.

## Import from RVTools

1. In RVTools, export all tabs to Excel (`.xlsx`).
2. Choose **Import**, select the file, then choose **Import**.
3. Read the result message, then the **Import Log** below it.

### File requirements

Headers must be in the first row. Upper and lower case do not matter.

| Tab | Required columns |
|---|---|
| `vInfo` | `VM`, `DNS Name`, `Powerstate` |
| `vNetwork` | `VM`, `IPv4 Address` |

Save old `.xls` files as `.xlsx` first. The page accepts `.xls`, but the import fails.

### What happens to each address

| Situation | Result | Counted as |
|---|---|---|
| New address inside a VLAN | Added as Assigned | Added |
| Already Assigned (or Reserved) | Device name and Last Seen updated | Updated |
| Manually assigned | Left alone, error logged | Error |
| Outside every VLAN | Left out, warning logged | Skipped |
| Repeated in the file | First one wins | Skipped |
| VM is powered off or missing from `vInfo` | Ignored | Not counted |
| Blank, or several addresses in one cell | Ignored | Not counted |

The device name comes from **DNS Name**. If that is blank, the device name is blank too.

### Reading the result

- **"Completed with errors"** usually just means a manual assignment was protected. It is logged even when both records describe the same machine.
- **"Import successful. Added: 0, Updated: 0, Skipped: 0"** means nothing usable was found. A tab or column is probably missing or misnamed. Nothing is written to the log in this case.
- **An error page** means nothing from that file was saved.

### Imports never release addresses

If a VM is deleted, powered off or given a new address, its old address stays **Assigned**. To find candidates for cleanup, look for an old **Last Seen** date on the IP Addresses page, then check before releasing. Last Seen is the time of the last import that included the address, not proof of network activity.

All times are shown in UTC.
