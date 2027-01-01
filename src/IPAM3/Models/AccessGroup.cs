using System.ComponentModel.DataAnnotations;

namespace IPAM3.Models;

/// <summary>The security group that grants a role, as saved from the Access screen.</summary>
public class AccessGroup
{
    [Key, StringLength(20)]
    public string Role { get; set; } = string.Empty;

    /// <summary>DOMAIN\Group or a SID. Blank means nobody gets the role.</summary>
    [Required(AllowEmptyStrings = true), StringLength(300)]
    public string GroupName { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [StringLength(256)]
    public string? UpdatedBy { get; set; }
}
