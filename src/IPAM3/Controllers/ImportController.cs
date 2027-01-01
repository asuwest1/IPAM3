using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using IPAM3.Data;
using IPAM3.Models;
using IPAM3.Security;
using IPAM3.Services;

namespace IPAM3.Controllers;

public class ImportController : Controller
{
    private readonly RvToolsImportService _importService;
    private readonly IpamDbContext _db;

    public ImportController(RvToolsImportService importService, IpamDbContext db)
    {
        _importService = importService;
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var logs = await _db.ImportLogs
            .OrderByDescending(l => l.Timestamp)
            .Take(100)
            .ToListAsync();

        return View(logs);
    }

    [Authorize(Policy = Policies.Import)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            TempData["Error"] = "Please select a file to upload.";
            return RedirectToAction(nameof(Index));
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext != ".xlsx" && ext != ".xls")
        {
            TempData["Error"] = "Only Excel files (.xlsx, .xls) are supported.";
            return RedirectToAction(nameof(Index));
        }

        using var stream = file.OpenReadStream();
        var result = await _importService.ImportAsync(stream, file.FileName);

        if (result.Errors > 0)
            TempData["Warning"] = $"Import completed with {result.Errors} error(s). " +
                $"Added: {result.Added}, Updated: {result.Updated}, Skipped: {result.Skipped}.";
        else
            TempData["Success"] = $"Import successful. Added: {result.Added}, " +
                $"Updated: {result.Updated}, Skipped: {result.Skipped}.";

        return RedirectToAction(nameof(Index));
    }
}
