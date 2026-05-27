using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IPAM3.Models;

public class Vlan
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(18)]
    public string Cidr { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<VlanTag> VlanTags { get; set; } = new List<VlanTag>();
    public ICollection<IpAddress> IpAddresses { get; set; } = new List<IpAddress>();

    [NotMapped]
    public int TotalAddresses => IpUtility.GetTotalUsableAddresses(Cidr);

    [NotMapped]
    public int AssignedCount => IpAddresses.Count(ip => ip.Status != IpStatus.Available);

    [NotMapped]
    public int AvailableCount => TotalAddresses - AssignedCount;
}
