using System.ComponentModel.DataAnnotations;

namespace IPAM3.Models;

public class VlanCreateViewModel
{
    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [RegularExpression(@"^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}/\d{1,2}$",
        ErrorMessage = "CIDR must be in format x.x.x.x/xx")]
    public string Cidr { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    public string? Tags { get; set; }
}

public class VlanEditViewModel : VlanCreateViewModel
{
    public int Id { get; set; }
}

public class IpAssignViewModel
{
    /// <summary>The record being edited, or null when assigning an address.</summary>
    public int? RecordId { get; set; }

    [Required]
    [RegularExpression(@"^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}$",
        ErrorMessage = "Must be a valid IPv4 address")]
    public string Address { get; set; } = string.Empty;

    [Required]
    [StringLength(255)]
    public string DeviceName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Notes { get; set; }

    public int? VlanId { get; set; }
}

public class VlanDetailViewModel
{
    public Vlan Vlan { get; set; } = null!;
    public List<IpAddressRow> IpAddresses { get; set; } = new();
    public int CurrentPage { get; set; }
    public int TotalPages { get; set; }
    public string? StatusFilter { get; set; }
    public string? SearchTerm { get; set; }
}

public class IpAddressRow
{
    public string Address { get; set; } = string.Empty;
    public IpStatus Status { get; set; }
    public string? DeviceName { get; set; }
    public string? Notes { get; set; }
    public DateTime? LastSeen { get; set; }
    public int? Id { get; set; }
}

public class DashboardViewModel
{
    public int TotalVlans { get; set; }
    public int TotalIpAddresses { get; set; }
    public int AssignedAddresses { get; set; }
    public int AvailableAddresses { get; set; }
    public int ManuallyAssigned { get; set; }
    public List<Vlan> Vlans { get; set; } = new();
    public List<ImportLog> RecentLogs { get; set; } = new();
}
