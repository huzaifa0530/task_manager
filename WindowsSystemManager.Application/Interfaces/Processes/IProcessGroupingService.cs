
using System.Collections.Generic;
using WindowsSystemManager.Application.DTOs.Processes;

namespace WindowsSystemManager.Application.Interfaces.Processes;

public interface IProcessGroupingService
{
    List<GroupedProcessDto> GroupProcesses(
        IEnumerable<ProcessDto> processes);
}
