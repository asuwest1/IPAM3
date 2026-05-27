using System.ComponentModel.DataAnnotations;

namespace IPAM3.Models;

public enum ImportLogLevel
{
    Info,
    Warning,
    Error
}

public class ImportLog
{
    public int Id { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    [StringLength(255)]
    public string? FileName { get; set; }

    public ImportLogLevel Level { get; set; }

    [Required]
    public string Message { get; set; } = string.Empty;

    [StringLength(15)]
    public string? IpAddress { get; set; }

    [StringLength(255)]
    public string? DeviceName { get; set; }
}
