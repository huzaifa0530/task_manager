using WindowsSystemManager.Application.DTOs.Peromomance.Users;
namespace WindowsSystemManager.Application.Interfaces.Perfomance;

public interface IUserPerformanceService
{
    Task<List<UserPerformanceDto>> GetUsersPerformanceAsync();
}