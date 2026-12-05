using System;
using System.Collections.Generic;
using System.Text;
using WindowsSystemManager.Application.DTOs.Services;

namespace WindowsSystemManager.Application.Interfaces.Services
{
{
    public enum ServiceAction { Start, Stop, Restart }

    public enum ServiceActionError { None, InvalidName, NotFound, AccessDenied, Timeout, Failed }

    public sealed record ServiceActionResult(
        ServiceActionError Error, string Message, ServiceDto? Service = null);

    public interface IServiceControlService
    {
        Task<ServiceActionResult> GetCurrent(string name, CancellationToken ct = default);

        Task<ServiceActionResult> Execute(string name, ServiceAction action, CancellationToken ct = default);
    }
}


