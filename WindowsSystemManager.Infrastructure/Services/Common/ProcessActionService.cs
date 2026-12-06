using System.ComponentModel;
using System.Diagnostics;
using WindowsSystemManager.Application.DTOs.Processes;
using WindowsSystemManager.Application.Interfaces.Processes;

namespace WindowsSystemManager.Infrastructure.Services.Common;

public sealed class ProcessActionService : IProcessActionService
{
    public void EndTask(int processId)
    {
        using Process process = Get(processId);
        process.Kill(entireProcessTree: false);
    }

    public void EndProcessTree(int processId)
    {
        using Process process = Get(processId);
        process.Kill(entireProcessTree: true);
    }

    public void SetPriority(int processId, ProcessPriorityLevel priority)
    {
        using Process process = Get(processId);

        process.PriorityClass = priority switch
        {
            ProcessPriorityLevel.Realtime => ProcessPriorityClass.RealTime,
            ProcessPriorityLevel.High => ProcessPriorityClass.High,
            ProcessPriorityLevel.AboveNormal => ProcessPriorityClass.AboveNormal,
            ProcessPriorityLevel.BelowNormal => ProcessPriorityClass.BelowNormal,
            ProcessPriorityLevel.Low => ProcessPriorityClass.Idle,
            _ => ProcessPriorityClass.Normal
        };
    }

    public void SetAffinity(int processId, IReadOnlyList<int> cores)
    {
        if (cores.Count == 0)
            throw new ArgumentException("At least one CPU core must be selected.");

        if (cores.Any(c => c < 0 || c >= Math.Min(Environment.ProcessorCount, 63)))
            throw new ArgumentException("Invalid CPU core index.");

        long mask = cores.Distinct().Aggregate(0L, (m, c) => m | (1L << c));

        using Process process = Get(processId);
        process.ProcessorAffinity = (IntPtr)mask;
    }

    public void OpenFileLocation(int processId)
    {
        string path = GetExecutablePath(processId)
            ?? throw new InvalidOperationException("The file location is not available for this process.");

        var startInfo = new ProcessStartInfo { UseShellExecute = false };

        if (OperatingSystem.IsWindows())
        {
            startInfo.FileName = "explorer.exe";
            startInfo.ArgumentList.Add($"/select,{path}");
        }
        else
        {
            startInfo.FileName = "xdg-open";
            startInfo.ArgumentList.Add(Path.GetDirectoryName(path) ?? "/");
        }

        try { Process.Start(startInfo)?.Dispose(); }
        catch (Win32Exception ex)
        {
            throw new InvalidOperationException("No file manager is available on this machine.", ex);
        }
    }

    private static string? GetExecutablePath(int processId)
    {
        if (OperatingSystem.IsLinux())
        {
            try { return new FileInfo($"/proc/{processId}/exe").ResolveLinkTarget(true)?.FullName; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        using Process process = Get(processId);
        return process.MainModule?.FileName;
    }

    private static Process Get(int processId)
    {
        if (processId <= 4 || processId == Environment.ProcessId)
            throw new InvalidOperationException("This process cannot be modified.");

        return Process.GetProcessById(processId);
    }

    public ProcessFilePropertiesDto GetFileProperties(int processId)
    {
        string path = GetExecutablePath(processId)
            ?? throw new InvalidOperationException("The file is not available for this process.");

        var file = new FileInfo(path);
        var dto = new ProcessFilePropertiesDto
        {
            Path = path,
            FileName = file.Name,
            SizeBytes = file.Exists ? file.Length : 0,
            Created = file.Exists ? file.CreationTime : null,
            Modified = file.Exists ? file.LastWriteTime : null
        };

        // Version resources exist only in Windows executables.
        if (OperatingSystem.IsWindows() && file.Exists)
        {
            var v = FileVersionInfo.GetVersionInfo(path);
            dto.Description = v.FileDescription ?? "";
            dto.Company = v.CompanyName ?? "";
            dto.ProductName = v.ProductName ?? "";
            dto.Version = v.FileVersion ?? "";
            dto.Copyright = v.LegalCopyright ?? "";
        }

        return dto;
    }
}