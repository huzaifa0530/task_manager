
using WindowsSystemManager.Application.DTOs.Processes;

namespace WindowsSystemManager.Application.Interfaces.Processes;

public enum ProcessPriorityLevel
{
    Realtime,
    High,
    AboveNormal,
    Normal,
    BelowNormal,
    Low
}

public interface IProcessActionService
{
    void EndTask(int processId);
    void EndProcessTree(int processId);
    void SetPriority(int processId, ProcessPriorityLevel priority);
    void SetAffinity(int processId, IReadOnlyList<int> cores);
    void OpenFileLocation(int processId);
    ProcessFilePropertiesDto GetFileProperties(int processId);
}
