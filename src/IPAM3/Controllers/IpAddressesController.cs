using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using IPAM3.Data;
using IPAM3.Models;
using IPAM3.Security;

namespace IPAM3.Controllers;

public class IpAddressesController : Controller
{
    private readonly IpamDbContext _db;
    private readonly IAuthorizationService _auth;

    public IpAddressesController(IpamDbContext db, IAuthorizationService auth)
    {
        _db = db;
        _auth = auth;
    }

    public async Task<IActionResult> Index(string? search, string? status, int page = 1)
    {
        var query = _db.IpAddresses
            .Include(ip => ip.Vlan)
            .AsQueryable();

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(ip =>
                ip.Address.Contains(search) ||
                (ip.DeviceName != null && ip.DeviceName.Contains(search)));
        }

        if (!string.IsNullOrEmpty(status) && Enum.TryParse<IpStatus>(status, out var statusEnum))
        {
            query = query.Where(ip => ip.Status == statusEnum);
        }

        var totalCount = await query.CountAsync();
        const int pageSize = 50;
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        page = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

        var ips = await query
            .OrderBy(ip => ip.Address)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.Search = search;
        ViewBag.Status = status;

        return View(ips);
    }

    [Authorize(Policy = Policies.Add)]
    public async Task<IActionResult> Assign(string? address, int? vlanId)
    {
        var model = new IpAssignViewModel
        {
            Address = address ?? string.Empty,
            VlanId = vlanId
        };

        // Show what is already recorded, so that editing one detail does not lose the others.
        var existing = await _db.IpAddresses.FirstOrDefaultAsync(ip => ip.Address == model.Address);
        if (existing != null)
        {
            model.RecordId = existing.Id;
            model.DeviceName = existing.DeviceName ?? string.Empty;
            model.Notes = existing.Notes;
        }

        return View(model);
    }

    [Authorize(Policy = Policies.Add)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(IpAssignViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        if (!System.Net.IPAddress.TryParse(model.Address, out _))
        {
            ModelState.AddModelError("Address", "Invalid IP address format.");
            return View(model);
        }

        var existing = await _db.IpAddresses.FirstOrDefaultAsync(ip => ip.Address == model.Address);

        // An edit must stay on the record it was opened for.
        if (model.RecordId.HasValue && existing?.Id != model.RecordId)
        {
            ModelState.AddModelError("Address",
                "This form can only change the address it was opened for, and that record has changed or been released. " +
                "Go back and open it again.");
            return View(model);
        }

        if (existing != null)
        {
            // Overwriting a record is an edit, which needs more than permission to add.
            if (!await _auth.CanAsync(User, Policies.EditAssignments))
            {
                ModelState.AddModelError("Address",
                    "This IP is already recorded, and you do not have permission to change it.");
                return View(model);
            }

            existing.DeviceName = model.DeviceName;
            existing.Notes = model.Notes;
            existing.Status = IpStatus.ManuallyAssigned;
            existing.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            var vlan = (await _db.Vlans.ToListAsync())
                .FirstOrDefault(v => IpUtility.IsInSubnet(model.Address, v.Cidr));

            if (vlan == null)
            {
                ModelState.AddModelError("Address", "This IP does not belong to any configured VLAN.");
                return View(model);
            }

            _db.IpAddresses.Add(new IpAddress
            {
                Address = model.Address,
                VlanId = vlan.Id,
                Status = IpStatus.ManuallyAssigned,
                DeviceName = model.DeviceName,
                Notes = model.Notes,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = $"IP {model.Address} manually assigned to '{model.DeviceName}'.";

        if (model.VlanId.HasValue)
            return RedirectToAction("Details", "Vlans", new { id = model.VlanId });

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = Policies.Delete)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Release(int id, int? vlanId)
    {
        var ip = await _db.IpAddresses.FindAsync(id);
        if (ip == null)
            return NotFound();

        _db.IpAddresses.Remove(ip);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"IP {ip.Address} released.";

        if (vlanId.HasValue)
            return RedirectToAction("Details", "Vlans", new { id = vlanId });

        return RedirectToAction(nameof(Index));
    }
}
