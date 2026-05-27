using System.ComponentModel.DataAnnotations;

namespace IPAM3.Models;

public enum IpStatus
{
    Available,
    Assigned,
    ManuallyAssigned,
    Reserved
}

public class IpAddress
{
    public int Id { get; set; }

    [Required]
    [StringLength(15)]
    public string Address { get; set; } = string.Empty;

    public int VlanId { get; set; }
    public Vlan Vlan { get; set; } = null!;

    public IpStatus Status { get; set; } = IpStatus.Available;

    [StringLength(255)]
    public string? DeviceName { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public DateTime? LastSeen { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}
