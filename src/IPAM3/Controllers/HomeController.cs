using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using IPAM3.Data;
using IPAM3.Models;

namespace IPAM3.Controllers;

public class HomeController : Controller
{
    private readonly IpamDbContext _db;

    public HomeController(IpamDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var vlans = await _db.Vlans
            .Include(v => v.VlanTags)
            .Include(v => v.IpAddresses)
            .OrderBy(v => v.Name)
            .ToListAsync();

        var allIps = vlans.SelectMany(v => v.IpAddresses).ToList();

        var model = new DashboardViewModel
        {
            TotalVlans = vlans.Count,
            TotalIpAddresses = vlans.Sum(v => v.TotalAddresses),
            AssignedAddresses = allIps.Count(ip => ip.Status == IpStatus.Assigned),
            ManuallyAssigned = allIps.Count(ip => ip.Status == IpStatus.ManuallyAssigned),
            AvailableAddresses = vlans.Sum(v => v.AvailableCount),
            Vlans = vlans,
            RecentLogs = await _db.ImportLogs
                .OrderByDescending(l => l.Timestamp)
                .Take(20)
                .ToListAsync()
        };

        return View(model);
    }
}
