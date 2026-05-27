using System.ComponentModel.DataAnnotations;

namespace IPAM3.Models;

public class VlanTag
{
    public int Id { get; set; }

    public int VlanId { get; set; }
    public Vlan Vlan { get; set; } = null!;

    [Required]
    [StringLength(100)]
    public string Tag { get; set; } = string.Empty;
}
