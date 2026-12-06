
namespace WindowsSystemManager.Application.DTOs.Processes;

public sealed class ProcessFilePropertiesDto
{
    public string Path { get; set; } = "";
    public string FileName { get; set; } = "";
    public long SizeBytes { get; set; }
    public DateTime? Created { get; set; }
    public DateTime? Modified { get; set; }
    public string Description { get; set; } = "";
    public string Company { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string Version { get; set; } = "";
    public string Copyright { get; set; } = "";
}
