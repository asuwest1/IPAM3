using System.ComponentModel.DataAnnotations;

namespace IPAM3.Models;

public class AccessViewModel
{
    [StringLength(300), Display(Name = "Admin group")]
    public string? Admin { get; set; }

    [StringLength(300), Display(Name = "Editor group")]
    public string? Editor { get; set; }

    [StringLength(300), Display(Name = "Viewer group")]
    public string? Viewer { get; set; }
}
