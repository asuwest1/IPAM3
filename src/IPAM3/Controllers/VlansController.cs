using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using IPAM3.Data;
using IPAM3.Models;
using IPAM3.Security;

namespace IPAM3.Controllers;

public class VlansController : Controller
{
    private readonly IpamDbContext _db;
    private readonly IAuthorizationService _auth;

    public VlansController(IpamDbContext db, IAuthorizationService auth)
    {
        _db = db;
        _auth = auth;
    }

    public async Task<IActionResult> Index()
    {
        var vlans = await _db.Vlans
            .Include(v => v.VlanTags)
            .Include(v => v.IpAddresses)
            .OrderBy(v => v.Name)
            .ToListAsync();

        return View(vlans);
    }

    [Authorize(Policy = Policies.Add)]
    public IActionResult Create()
    {
        return View(new VlanCreateViewModel());
    }

    [Authorize(Policy = Policies.Add)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VlanCreateViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        if (await _db.Vlans.AnyAsync(v => v.Cidr == model.Cidr))
        {
            ModelState.AddModelError("Cidr", "This CIDR already exists.");
            return View(model);
        }

        var cidrError = IpUtility.GetVlanCidrError(model.Cidr);
        if (cidrError != null)
        {
            ModelState.AddModelError("Cidr", cidrError);
            return View(model);
        }

        var vlan = new Vlan
        {
            Name = model.Name,
            Cidr = model.Cidr,
            Description = model.Description
        };

        _db.Vlans.Add(vlan);
        await _db.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(model.Tags))
        {
            var tags = model.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var tag in tags)
            {
                _db.VlanTags.Add(new VlanTag { VlanId = vlan.Id, Tag = tag });
            }
            await _db.SaveChangesAsync();
        }

        TempData["Success"] = $"VLAN '{vlan.Name}' created successfully.";
        return RedirectToAction(nameof(Details), new { id = vlan.Id });
    }

    public async Task<IActionResult> Details(int id, string? status, string? search, int page = 1)
    {
        var vlan = await _db.Vlans
            .Include(v => v.VlanTags)
            .Include(v => v.IpAddresses)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (vlan == null)
            return NotFound();

        // VLANs saved before CIDRs were fully validated may still hold an unusable one.
        var cidrError = IpUtility.GetVlanCidrError(vlan.Cidr);
        if (cidrError != null)
        {
            if (!await _auth.CanAsync(User, Policies.Edit))
            {
                TempData["Error"] = $"VLAN '{vlan.Name}' cannot be displayed. {cidrError} Ask an administrator to correct it.";
                return RedirectToAction(nameof(Index));
            }

            TempData["Error"] = $"VLAN '{vlan.Name}' cannot be displayed. {cidrError} Please correct it.";
            return RedirectToAction(nameof(Edit), new { id = vlan.Id });
        }

        var allUsableAddresses = IpUtility.GetAllUsableAddresses(vlan.Cidr).ToList();
        var assignedDict = vlan.IpAddresses.ToDictionary(ip => ip.Address);

        var rows = allUsableAddresses.Select(addr =>
        {
            if (assignedDict.TryGetValue(addr, out var ip))
                return new IpAddressRow
                {
                    Address = addr,
                    Status = ip.Status,
                    DeviceName = ip.DeviceName,
                    Notes = ip.Notes,
                    LastSeen = ip.LastSeen,
                    Id = ip.Id
                };
            return new IpAddressRow { Address = addr, Status = IpStatus.Available };
        }).ToList();

        if (!string.IsNullOrEmpty(status))
        {
            if (Enum.TryParse<IpStatus>(status, out var statusEnum))
                rows = rows.Where(r => r.Status == statusEnum).ToList();
        }

        if (!string.IsNullOrEmpty(search))
        {
            rows = rows.Where(r =>
                r.Address.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (r.DeviceName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
            ).ToList();
        }

        const int pageSize = 50;
        var totalPages = (int)Math.Ceiling(rows.Count / (double)pageSize);
        page = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

        var model = new VlanDetailViewModel
        {
            Vlan = vlan,
            IpAddresses = rows.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            CurrentPage = page,
            TotalPages = totalPages,
            StatusFilter = status,
            SearchTerm = search
        };

        return View(model);
    }

    [Authorize(Policy = Policies.Edit)]
    public async Task<IActionResult> Edit(int id)
    {
        var vlan = await _db.Vlans
            .Include(v => v.VlanTags)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (vlan == null)
            return NotFound();

        var model = new VlanEditViewModel
        {
            Id = vlan.Id,
            Name = vlan.Name,
            Cidr = vlan.Cidr,
            Description = vlan.Description,
            Tags = string.Join(", ", vlan.VlanTags.Select(t => t.Tag))
        };

        return View(model);
    }

    [Authorize(Policy = Policies.Edit)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VlanEditViewModel model)
    {
        if (id != model.Id)
            return NotFound();

        if (!ModelState.IsValid)
            return View(model);

        var vlan = await _db.Vlans
            .Include(v => v.VlanTags)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (vlan == null)
            return NotFound();

        if (await _db.Vlans.AnyAsync(v => v.Cidr == model.Cidr && v.Id != id))
        {
            ModelState.AddModelError("Cidr", "This CIDR already exists.");
            return View(model);
        }

        var cidrError = IpUtility.GetVlanCidrError(model.Cidr);
        if (cidrError != null)
        {
            ModelState.AddModelError("Cidr", cidrError);
            return View(model);
        }

        vlan.Name = model.Name;
        vlan.Cidr = model.Cidr;
        vlan.Description = model.Description;
        vlan.UpdatedAt = DateTime.UtcNow;

        _db.VlanTags.RemoveRange(vlan.VlanTags);
        if (!string.IsNullOrWhiteSpace(model.Tags))
        {
            var tags = model.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var tag in tags)
            {
                _db.VlanTags.Add(new VlanTag { VlanId = vlan.Id, Tag = tag });
            }
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = $"VLAN '{vlan.Name}' updated successfully.";
        return RedirectToAction(nameof(Details), new { id = vlan.Id });
    }

    [Authorize(Policy = Policies.Delete)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var vlan = await _db.Vlans.FindAsync(id);
        if (vlan == null)
            return NotFound();

        _db.Vlans.Remove(vlan);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"VLAN '{vlan.Name}' deleted.";
        return RedirectToAction(nameof(Index));
    }
}
