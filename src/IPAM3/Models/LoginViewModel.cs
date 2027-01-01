using System.ComponentModel.DataAnnotations;

namespace IPAM3.Models;

public class LoginViewModel
{
    [Required, StringLength(100), Display(Name = "User name")]
    public string UserName { get; set; } = string.Empty;

    [Required, StringLength(200), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}
