// Projec
namespace WindowsSystemManager.Application.DTOs.Services;

public sealed class ServiceDto
{
    public string Name { get; set; } = "";
    public int? Pid { get; set; }
    public string Description { get; set; } = "";
    public string Status { get; set; } = "";
    public string Group { get; set; } = "";
}