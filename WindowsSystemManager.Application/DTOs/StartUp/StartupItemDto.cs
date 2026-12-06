namespace WindowsSystemManager.Application.DTOs.Startup;

public sealed class StartupItemDto
{
    public string Name { get; set; } = "";
    public string Publisher { get; set; } = "";

    public string Status { get; set; } = "Enabled";
    public string StartupImpact { get; set; } = "Not measured";

    public string StartupType { get; set; } = "";
    public string Command { get; set; } = "";
    public string Location { get; set; } = "";
    public string Id { get; set; } = "";
}