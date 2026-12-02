using WindowsSystemManager.Application.DTOs.User;
namespace WindowsSystemManager.Application.Interfaces.User;

public interface IUserPerformanceService
{
    Task<List<UserPerformanceDto>> GetUsersPerformanceAsync();
}