using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using IPAM3.Data;
using IPAM3.Models;

namespace IPAM3.Services;

public class RvToolsImportResult
{
    public int TotalProcessed { get; set; }
    public int Added { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
    public int Errors { get; set; }
    public List<string> Messages { get; set; } = new();
}

public class RvToolsImportService
{
    private readonly IpamDbContext _db;
    private readonly ILogger<RvToolsImportService> _logger;

    public RvToolsImportService(IpamDbContext db, ILogger<RvToolsImportService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<RvToolsImportResult> ImportAsync(Stream fileStream, string fileName)
    {
        var result = new RvToolsImportResult();

        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        using var package = new ExcelPackage(fileStream);

        var vmData = ExtractVmData(package, result);
        if (vmData.Count == 0)
        {
            result.Messages.Add("No valid VM data found in the RVTools export.");
            return result;
        }

        var vlans = await _db.Vlans.ToListAsync();
        var existingIps = await _db.IpAddresses.ToDictionaryAsync(ip => ip.Address);

        var now = DateTime.UtcNow;

        // Mark all non-manual IPs as potentially stale before import
        var rvtoolsIps = await _db.IpAddresses
            .Where(ip => ip.Status == IpStatus.Assigned)
            .ToListAsync();

        var seenAddresses = new HashSet<string>();

        foreach (var vm in vmData)
        {
            result.TotalProcessed++;

            if (string.IsNullOrWhiteSpace(vm.IpAddress))
            {
                result.Skipped++;
                continue;
            }

            if (!seenAddresses.Add(vm.IpAddress))
            {
                result.Skipped++;
                continue;
            }

            var matchingVlan = vlans.FirstOrDefault(v => IpUtility.IsInSubnet(vm.IpAddress, v.Cidr));
            if (matchingVlan == null)
            {
                await LogImport(fileName, ImportLogLevel.Warning,
                    $"IP {vm.IpAddress} ({vm.DnsName}) does not belong to any configured VLAN.",
                    vm.IpAddress, vm.DnsName);
                result.Messages.Add($"Warning: IP {vm.IpAddress} ({vm.DnsName}) not in any VLAN.");
                result.Skipped++;
                continue;
            }

            if (existingIps.TryGetValue(vm.IpAddress, out var existingIp))
            {
                if (existingIp.Status == IpStatus.ManuallyAssigned)
                {
                    await LogImport(fileName, ImportLogLevel.Error,
                        $"IP {vm.IpAddress} is manually assigned to '{existingIp.DeviceName}'. " +
                        $"RVTools reports it assigned to '{vm.DnsName}'. Skipping update.",
                        vm.IpAddress, vm.DnsName);
                    result.Messages.Add($"Error: IP {vm.IpAddress} is manually assigned to " +
                        $"'{existingIp.DeviceName}', but RVTools shows '{vm.DnsName}'.");
                    result.Errors++;
                    continue;
                }

                existingIp.DeviceName = vm.DnsName;
                existingIp.Status = IpStatus.Assigned;
                existingIp.LastSeen = now;
                existingIp.UpdatedAt = now;
                result.Updated++;
            }
            else
            {
                var newIp = new IpAddress
                {
                    Address = vm.IpAddress,
                    VlanId = matchingVlan.Id,
                    Status = IpStatus.Assigned,
                    DeviceName = vm.DnsName,
                    LastSeen = now,
                    CreatedAt = now
                };
                _db.IpAddresses.Add(newIp);
                existingIps[vm.IpAddress] = newIp;
                result.Added++;
            }
        }

        await LogImport(fileName, ImportLogLevel.Info,
            $"Import complete. Processed: {result.TotalProcessed}, Added: {result.Added}, " +
            $"Updated: {result.Updated}, Skipped: {result.Skipped}, Errors: {result.Errors}");

        await _db.SaveChangesAsync();
        return result;
    }

    private List<VmRecord> ExtractVmData(ExcelPackage package, RvToolsImportResult result)
    {
        var records = new List<VmRecord>();

        var vInfoSheet = package.Workbook.Worksheets.FirstOrDefault(ws =>
            ws.Name.Equals("vInfo", StringComparison.OrdinalIgnoreCase));
        var vNetworkSheet = package.Workbook.Worksheets.FirstOrDefault(ws =>
            ws.Name.Equals("vNetwork", StringComparison.OrdinalIgnoreCase));

        if (vInfoSheet == null || vNetworkSheet == null)
        {
            result.Messages.Add("RVTools file must contain both 'vInfo' and 'vNetwork' tabs.");
            return records;
        }

        // Parse vInfo: get VM name -> DNS Name mapping, filtering out powered-off VMs
        var vmDnsMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var vInfoHeaders = GetHeaderMap(vInfoSheet);

        if (!vInfoHeaders.ContainsKey("VM") || !vInfoHeaders.ContainsKey("DNS Name") || !vInfoHeaders.ContainsKey("Powerstate"))
        {
            result.Messages.Add("vInfo tab missing required columns: VM, DNS Name, Powerstate.");
            return records;
        }

        var vmCol = vInfoHeaders["VM"];
        var dnsCol = vInfoHeaders["DNS Name"];
        var powerCol = vInfoHeaders["Powerstate"];

        for (int row = 2; row <= vInfoSheet.Dimension.End.Row; row++)
        {
            var powerState = vInfoSheet.Cells[row, powerCol].Text?.Trim();
            if (string.Equals(powerState, "poweredOff", StringComparison.OrdinalIgnoreCase))
                continue;

            var vmName = vInfoSheet.Cells[row, vmCol].Text?.Trim();
            var dnsName = vInfoSheet.Cells[row, dnsCol].Text?.Trim();

            if (!string.IsNullOrEmpty(vmName))
                vmDnsMap[vmName] = dnsName ?? vmName;
        }

        // Parse vNetwork: get IP addresses
        var vNetHeaders = GetHeaderMap(vNetworkSheet);

        if (!vNetHeaders.ContainsKey("VM") || !vNetHeaders.ContainsKey("IPv4 Address"))
        {
            result.Messages.Add("vNetwork tab missing required columns: VM, IPv4 Address.");
            return records;
        }

        var netVmCol = vNetHeaders["VM"];
        var ipCol = vNetHeaders["IPv4 Address"];

        for (int row = 2; row <= vNetworkSheet.Dimension.End.Row; row++)
        {
            var vmName = vNetworkSheet.Cells[row, netVmCol].Text?.Trim();
            var ipAddress = vNetworkSheet.Cells[row, ipCol].Text?.Trim();

            if (string.IsNullOrEmpty(vmName) || string.IsNullOrEmpty(ipAddress))
                continue;

            if (!System.Net.IPAddress.TryParse(ipAddress, out _))
                continue;

            if (!vmDnsMap.TryGetValue(vmName, out var dnsName))
                continue;

            records.Add(new VmRecord { IpAddress = ipAddress, DnsName = dnsName });
        }

        return records;
    }

    private static Dictionary<string, int> GetHeaderMap(ExcelWorksheet sheet)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (sheet.Dimension == null) return map;

        for (int col = 1; col <= sheet.Dimension.End.Column; col++)
        {
            var header = sheet.Cells[1, col].Text?.Trim();
            if (!string.IsNullOrEmpty(header) && !map.ContainsKey(header))
                map[header] = col;
        }
        return map;
    }

    private async Task LogImport(string? fileName, ImportLogLevel level, string message,
        string? ipAddress = null, string? deviceName = null)
    {
        var log = new ImportLog
        {
            FileName = fileName,
            Level = level,
            Message = message,
            IpAddress = ipAddress,
            DeviceName = deviceName
        };
        _db.ImportLogs.Add(log);
        _logger.Log(level == ImportLogLevel.Error ? LogLevel.Error : LogLevel.Information, message);
    }

    private class VmRecord
    {
        public string IpAddress { get; set; } = string.Empty;
        public string DnsName { get; set; } = string.Empty;
    }
}
