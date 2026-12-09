# System Monitor

A cross-platform system monitoring and management application built with **Next.js, React, TypeScript, C#, and ASP.NET Core Web API**.

System Monitor provides a centralized interface for viewing system resources, inspecting running processes, monitoring users and services, and managing supported operating-system features. Its backend uses a Clean Architecture structure and selects platform-specific implementations for Windows and Linux while keeping shared API contracts wherever possible.

> **Project status:** This README describes the combined frontend and backend application. Some metrics and management operations depend on the operating system, hardware, drivers, and permissions. Check the Known Limitations section before assuming feature parity between Windows and Linux.

---

## Contents

- [Overview](#overview)
- [Features](#features)
- [Technology Stack](#technology-stack)
- [Architecture](#architecture)
- [Repository Structure](#repository-structure)
- [How the Application Works](#how-the-application-works)
- [Requirements](#requirements)
- [Getting Started](#getting-started)
- [Running the Application](#running-the-application)
- [Using System Monitor](#using-system-monitor)
- [Backend API](#backend-api)
- [Configuration](#configuration)
- [Windows and Linux Support](#windows-and-linux-support)
- [Build and Publish](#build-and-publish)
- [Testing](#testing)
- [Security and Permissions](#security-and-permissions)
- [Troubleshooting](#troubleshooting)
- [Known Limitations](#known-limitations)
- [Development Guidelines](#development-guidelines)
- [Future Improvements](#future-improvements)
- [License](#license)

---

## Overview

System Monitor is designed to make operating-system information easier to inspect through a graphical interface.

The application has two main parts:

1. **Frontend:** A web interface built with Next.js, React, and TypeScript. It presents monitoring information and sends requests to the backend.
2. **Backend:** An ASP.NET Core Web API written in C#. It collects system information, performs supported management operations, and returns structured JSON responses.

The backend is designed around shared application interfaces and data-transfer objects. Windows and Linux can use different infrastructure implementations behind those shared contracts.

### Project goals

- Display current CPU, memory, disk, GPU, and network information.
- List running processes and provide supported process actions.
- Show user sessions and their associated processes.
- Display startup applications and system services.
- Present current metrics and recent performance history.
- Keep frontend communication independent of operating-system-specific APIs.
- Use a maintainable backend architecture that can be extended.

---

## Features

### Processes

- View running processes.
- Inspect process information.
- Group related processes where supported by the frontend and API.
- View process resource usage when the operating system provides it.
- Perform supported process actions, such as ending a process.
- Retrieve additional process details.

Process actions may require elevated permissions. A process can also exit between the time it is listed and the time an action is requested.

### Performance

The Performance area provides resource monitoring for the main hardware components.

| Resource | Information |
|---|---|
| CPU | Utilization, processor information, speed, cores, logical processors, cache information, and system statistics where available |
| Memory | Total, used and available RAM, utilization, commit information, cache and pool information where available |
| Disk | Device model, capacity, activity, response time, read and write rates where available |
| GPU | Adapter and driver information, engine utilization and memory information where supported |
| Network | Network interface information and traffic rates where supported |

Performance values are sampled over time. The displayed value may differ slightly from Windows Task Manager or another monitoring utility because sampling intervals and metric definitions can differ.

### Users

- View user sessions.
- Display session status and identifiers.
- Show process counts and resource usage where available.
- Expand a user session to inspect its associated processes.

### Startup Applications

- View applications configured to start with the operating system.
- Inspect startup entry information.
- Enable or disable supported startup entries where implemented.

### Services

- View system service information.
- Inspect service status.
- Start, stop, or restart supported services where implemented.

### Application History

The backend includes a Windows-specific application-history implementation. Its availability depends on Windows facilities, permissions, and the collected data. It should not be treated as a cross-platform equivalent on Linux.

---

## Technology Stack

### Frontend

| Technology | Role |
|---|---|
| Next.js | Frontend application framework |
| React | Component-based user interface |
| TypeScript | Typed application code |
| Tailwind CSS | Styling |
| Lucide React | Interface icons |
| Fetch API | HTTP communication with the backend |

### Backend

| Technology | Role |
|---|---|
| C# | Backend language |
| .NET 10 | Runtime and development platform |
| ASP.NET Core Web API | HTTP API |
| Dependency Injection | Service registration and platform selection |
| WMI | Windows system and hardware information |
| PDH / Performance Counters | Windows performance measurements |
| Windows native APIs | Windows process and system operations |
| ETW | Windows event tracing where implemented |
| `/proc` and `/sys` | Linux system information |
| OpenAPI | API description during development |

---

## Architecture

The backend follows **Clean Architecture** principles. Responsibilities are separated so that controllers do not need to know how Windows or Linux collects a particular metric.

```text
                         SYSTEM MONITOR
                                |
                 +--------------+--------------+
                 |                             |
                 v                             v
          NEXT.JS FRONTEND              ASP.NET CORE API
                 |                             |
                 | HTTP / JSON                 v
                 |                      API Controllers
                 |                             |
                 |                             v
                 |                    Application Interfaces
                 |                             |
                 |                             v
                 |                    Dependency Injection
                 |                             |
                 |                  +----------+----------+
                 |                  |                     |
                 |                  v                     v
                 |          Windows Services        Linux Services
                 |                  |                     |
                 |                  v                     v
                 |          Windows APIs             Linux APIs
                 |          WMI / PDH / ETW           /proc /sys
                 |                  |                     |
                 +<-----------------+---------------------+
                         JSON responses
```

### Backend layers

#### API — `WindowsSystemManager.API`

The API project is the HTTP entry point.

Responsibilities:

- Define controllers and routes.
- Receive and validate HTTP requests.
- Call application interfaces.
- Return HTTP responses and JSON data.
- Configure middleware, hosting, and dependency injection.

Controllers should remain focused on HTTP concerns. Operating-system collection logic belongs in Infrastructure.

#### Application — `WindowsSystemManager.Application`

The Application project defines shared application contracts and data structures.

Responsibilities:

- Service interfaces.
- Data Transfer Objects (DTOs).
- Shared application-level operations.
- Contracts used by controllers and infrastructure implementations.

For example, a controller can depend on `IProcessService` without knowing which operating-system implementation provides it.

#### Domain — `indowsSystemManager.Domain`

The Domain project is the central location for domain concepts and models. Domain code should not depend on Windows APIs, Linux system files, or ASP.NET Core controllers.

#### Infrastructure — `WindowsSystemManager.Infrastructure`

Infrastructure contains implementations that communicate with the operating system.

Responsibilities:

- Read system and hardware information.
- Collect performance metrics.
- Enumerate and inspect processes.
- Perform supported process operations.
- Retrieve user and session information.
- Retrieve startup entries and services.
- Manage supported operating-system resources.
- Maintain in-memory metric caches.
- Implement Windows-specific and Linux-specific services.

### Why this architecture?

- **Separation of concerns:** Each project has a clear responsibility.
- **Testability:** Application contracts can be tested independently from native operating-system calls.
- **Maintainability:** Platform-specific code is kept out of controllers and frontend components.
- **Extensibility:** New operating-system implementations can be added behind existing interfaces.
- **Consistent API:** The frontend can use shared endpoints and response contracts where the feature is supported on both platforms.

---

## Cross-platform design

Windows and Linux expose system information through different APIs. System Monitor handles this in Infrastructure rather than duplicating the entire API.

The general selection flow is:

1. The application starts.
2. Infrastructure dependency injection checks the current operating system.
3. The appropriate Windows or Linux implementation is registered.
4. Controllers call the shared application interface.
5. The selected implementation collects information from the operating system.
6. The application returns a shared DTO where the feature has a common contract.

| Area | Windows sources | Linux sources |
|---|---|---|
| Processes | Windows process APIs | `/proc` |
| CPU | Windows system APIs and performance counters | `/proc/stat` and CPU information |
| Memory | Windows memory APIs and WMI | `/proc/meminfo` and related interfaces |
| Disk | WMI and Windows performance counters | Linux storage and system interfaces |
| GPU | Windows driver and performance-counter facilities | Depends on available drivers and Linux interfaces |
| Network | Windows networking facilities and ETW where implemented | Linux network interfaces and system files |
| Services | Windows Service Control Manager | Linux service manager |
| Startup | Windows startup mechanisms | Linux startup mechanisms |

Not all operating-system features have an equivalent implementation. Unsupported information should be reported as unavailable rather than fabricated.

---

## Repository Structure

The repository is organized as a combined application with frontend and backend source directories.

```text
SystemMonitor/
|
|-- frontend/
|   |-- public/
|   |-- src/
|   |   |-- components/
|   |   |-- services/
|   |   |-- types/
|   |   |-- ...
|   |-- package.json
|   |-- package-lock.json
|   |-- next.config.*
|   |-- tsconfig.json
|   |-- .env.local.example
|   |
|-- WindowsSystemManager.API/
|   |-- Controllers/
|   |-- Properties/
|   |-- Program.cs
|   |-- appsettings.json
|   |-- WindowsSystemManager.API.csproj
|   |
|-- WindowsSystemManager.Application/
|   |-- DTOs/
|   |-- Interfaces/
|   |
|-- WindowsSystemManager.Infrastructure/
|   |-- Services/
|   |   |-- Common/
|   |   |-- Window/
|   |   |-- Linux/
|   |-- DependencyInjection.cs
|   |
|-- indowsSystemManager.Domain/
|
|-- publish-linux/
|-- WindowsSystemManager.slnx
|-- .gitignore
|-- README.md
```

The frontend tree above is a logical overview. Individual source folders can vary as the frontend evolves. Keep the actual directory names in this README synchronized with the repository.

---

## How the Application Works

A typical performance request follows this flow:

1. The user opens a page in the frontend.
2. The frontend requests data from the ASP.NET Core API.
3. An API controller receives the request.
4. The controller calls an Application interface.
5. Dependency Injection provides the platform-specific implementation.
6. Infrastructure collects the required information.
7. The application maps the result to a DTO.
8. The API serializes the DTO as JSON.
9. The frontend maps the JSON response to its TypeScript model.
10. React updates the displayed interface.

### Background monitoring

Some performance information is collected by background services at regular intervals. These services update in-memory caches. API requests can then retrieve current values and recent history without requiring every HTTP request to initialize a new collector.

The configured frontend polling interval and backend sampling interval are separate concepts. A frontend refresh does not necessarily mean that the operating system was sampled at that exact moment.

---

## Requirements

Install these tools before running the project:

| Software | Purpose |
|---|---|
| Git | Clone and update the repository |
| .NET 10 SDK | Build and run the backend |
| Node.js | Run the Next.js frontend |
| npm | Install frontend packages |
| Visual Studio or VS Code | Development environment |
| Windows or Linux | Target operating system |

Use a Node.js version supported by the installed Next.js version. Check the frontend `package.json` for the exact project dependencies and scripts.

---

## Getting Started

### 1. Clone the repository

```bash
git clone https://github.com/huzaifa0530/task_manager.git
cd task_manager
```

### 2. Restore and build the backend

From the repository root:

```bash
dotnet restore WindowsSystemManager.slnx
dotnet build WindowsSystemManager.slnx
```

If the solution file has a different name in your local checkout, use the actual `.sln` or `.slnx` filename.

### 3. Install frontend dependencies

Open a second terminal:

```bash
cd frontend
npm install
```

If your frontend directory is named differently, use that directory instead.

### 4. Configure the frontend API URL

Find the API base URL in the frontend telemetry or API service file. The development configuration used by this project has been:

```typescript
const API_BASE_URL = 'https://localhost:7236';
```

If you use HTTP instead, set the URL to the backend's HTTP address:

```typescript
const API_BASE_URL = 'http://localhost:5062';
```

Use the same protocol and port that the backend is actually listening on.

If the project uses an environment variable for the API URL, configure it in the frontend's local environment file instead of hardcoding it.

### 5. Configure CORS

The backend must allow the frontend's development origin.

For example, if the frontend runs at `http://localhost:5173`, allow that exact origin in the API's CORS configuration.

If your Next.js project runs on its default port, the origin is commonly `http://localhost:3000` instead. The allowed origin must match the actual browser address.

Do not use unrestricted CORS in production.

---

## Running the Application

Run the backend and frontend in separate terminals.

### Terminal 1 — Backend API

From the repository root:

```bash
dotnet run --project WindowsSystemManager.API
```

The configured development endpoints have been:

| Protocol | Address |
|---|---|
| HTTPS | `https://localhost:7236` |
| HTTP | `http://localhost:5062` |

The actual addresses are controlled by the ASP.NET Core launch profile and hosting configuration. Check the terminal output if they differ.

### Terminal 2 — Frontend

```bash
cd frontend
npm run dev
```

Open the local URL printed by Next.js. The default Next.js development URL is:

```text
http://localhost:3000
```

If the project has a custom development script or port, use the URL printed in the terminal.

### Verify the backend

Try a GET request in a browser or API client:

```text
https://localhost:7236/api/Processes
```

You can also test with curl:

```bash
curl -k https://localhost:7236/api/Processes
```

The `-k` option skips certificate verification and is for local development testing only. Do not use it as a production security practice.

### Startup order

1. Start the backend API.
2. Confirm that it is listening on the expected address.
3. Start the frontend.
4. Open the frontend in your browser.
5. Navigate through the monitoring sections.
6. If data does not load, check the API URL, CORS configuration, certificate, and backend logs.

---

## Using System Monitor

### 1. Open the application

Start both the backend and frontend, then open the frontend development URL in your browser.

### 2. Processes

Open the **Processes** section to inspect running applications and processes.

Depending on the implemented features, you can inspect resource usage, expand grouped processes, view process details, and perform supported process actions.

Be careful when ending processes. Ending an essential operating-system process may cause instability or data loss.

### 3. Performance

Open **Performance** to inspect system resource usage.

Select the available CPU, Memory, Disk, GPU, or Network views to inspect current measurements and historical graphs.

Some fields may show unavailable values if the operating system, hardware, driver, or permissions do not expose them.

### 4. Users

Open **Users** to view available user sessions. Expand a session to inspect the processes associated with it where supported.

### 5. Startup Apps

Open **Startup Apps** to inspect applications configured to run at startup. Use state-changing controls only for entries supported by the current platform.

### 6. Services

Open **Services** to inspect available system services. Starting, stopping, or restarting services may require administrator or root permissions.

### 7. Application History

Open **App History** to view the information collected by the Windows-specific application history implementation. This feature does not have guaranteed Linux parity.

---

## Backend API

The API uses HTTP endpoints and JSON responses. The routes below are representative routes from the current backend work; always check the controller route attributes in the checked-out source for the authoritative route and HTTP method.

### Performance

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/PerformanceHeader` | Performance overview |
| GET | `/api/performance/cpu` | CPU metrics |
| GET | `/api/MemoryPerformance` | Memory metrics |
| GET | `/api/DiskPerformance` | Disk metrics |
| GET | `/api/GpuPerformance` | GPU metrics |
| GET | `/api/NetworkPerformance/wifi` | Wi-Fi/network metrics |
| GET | `/api/performance/app-history` | Application history |

### Processes

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/Processes` | Process list |
| GET | `/api/Processes/{pid}` | Individual process |
| GET | `/api/Processes/grouped` | Grouped processes, where registered |
| GET | `/api/process-details` | Process detail list, where registered |
| GET | `/api/process-details/{pid}` | Details for a process, where registered |

Process action routes and request bodies should be checked in the corresponding controller before use. Do not assume an action route or HTTP method based only on its name.

### Users

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/UsersPerformance` | User/session performance |

### Services

The service controller uses a route structure based on the service name and action. Check its route attributes for the exact base route and supported HTTP methods.

Example route pattern:

```text
/{service-name}/current
/{service-name}/actions/{action}
```

### Startup

Check the startup controller for the exact routes and methods available in the current build.

### Example request

```bash
curl -k https://localhost:7236/api/performance/cpu
```

Example response shape (illustrative only):

```json
{
  "utilization": 35.5,
  "processorName": "Example Processor",
  "speedGHz": 2.4,
  "baseSpeedGHz": 2.6,
  "cores": 4,
  "logicalProcessors": 8,
  "history": []
}
```

Actual response properties depend on the current DTO. Use the DTO definitions as the source of truth.

---

## Configuration

### Backend

Review these files:

- `WindowsSystemManager.API/appsettings.json`
- `WindowsSystemManager.API/appsettings.Development.json`
- `WindowsSystemManager.API/Properties/launchSettings.json`
- `WindowsSystemManager.API/Program.cs`

These files control application configuration, development launch profiles, middleware, and hosting behavior.

### Frontend

Review:

- `frontend/package.json` for available scripts and dependencies.
- The API or telemetry service file for the backend base URL.
- The frontend environment files, if the project uses them.
- The frontend TypeScript types for the expected API response structure.

Do not commit local secrets or machine-specific credentials.

### CORS

The frontend and backend may run on different ports, which makes them different browser origins. Configure the backend to allow the exact frontend development origin.

For production, allow only the actual deployed frontend origin.

---

## Windows and Linux Support

The backend uses platform-specific infrastructure implementations. Support must be evaluated per module.

| Module | Windows | Linux |
|---|---|---|
| Process monitoring | Windows implementation | Linux implementation |
| CPU monitoring | Windows implementation | Linux implementation |
| Memory monitoring | Windows implementation | Linux implementation |
| Disk monitoring | Windows-specific collection | Linux-specific collection |
| GPU monitoring | Windows driver/counter dependent | Hardware/driver dependent |
| Network monitoring | Windows-specific collection | Linux-specific collection |
| User monitoring | Windows session implementation | Linux user/process implementation |
| Startup applications | Windows startup implementation | Linux startup implementation |
| Services | Windows service implementation | Linux service-manager implementation |
| Application history | Windows-specific implementation | No equivalent guaranteed |

The table describes the architecture and current project direction, not a guarantee that every operation is fully implemented or identical on every machine.

---

## Build and Publish

### Build the solution

```bash
dotnet build WindowsSystemManager.slnx -c Release
```

### Publish the Windows target

```bash
dotnet publish WindowsSystemManager.API/WindowsSystemManager.API.csproj \
  -c Release \
  -f net10.0-windows10.0.19041.0 \
  -o publish-windows
```

### Publish the general .NET target for Linux

```bash
dotnet publish WindowsSystemManager.API/WindowsSystemManager.API.csproj \
  -c Release \
  -f net10.0 \
  -o publish-linux
```

For a deployment that requires a specific runtime identifier, publish with the appropriate RID for the target machine and verify any native dependencies.

### Run a published build

From the publish directory:

```bash
dotnet WindowsSystemManager.API.dll
```

Configure the listening URL and environment for the deployment. Do not assume the development ports will be used automatically in production.

---

## Testing

Testing should cover both shared application behavior and operating-system-specific infrastructure.

Recommended validation areas:

- Solution restore and build.
- API startup and endpoint responses.
- DTO and frontend mapping consistency.
- Dependency injection platform selection.
- Process enumeration and process actions.
- CPU utilization calculations.
- Memory measurements.
- Disk activity and capacity.
- GPU metrics where supported.
- Network measurements.
- User-session grouping.
- Startup entries.
- Service operations.
- Cancellation and error handling.
- Background service stability.

Run tests available in the repository with:

```bash
dotnet test
```

For the frontend, inspect the scripts in `frontend/package.json`. Run the configured lint, type-check, and test scripts if they are present.

Validate Windows and Linux separately. A successful build does not prove that every native monitoring operation works on the target operating system.

---

## Security and Permissions

System Monitor can expose sensitive system information and perform privileged operations.

- Run with the minimum permissions required.
- Some Windows operations may require Administrator privileges.
- Some Linux operations may require root privileges or specific capabilities.
- Protect management endpoints from unauthorized access.
- Do not expose a privileged local API to an untrusted network.
- Use HTTPS in production.
- Configure authentication and authorization before remote deployment.
- Validate all incoming request data on the backend.
- Do not store secrets in source control.
- Do not rely on frontend controls as a security boundary.

---

## Troubleshooting

### Backend build fails

Check the installed SDK:

```bash
dotnet --info
```

Then restore and build:

```bash
dotnet restore WindowsSystemManager.slnx
dotnet build WindowsSystemManager.slnx
```

### Frontend dependencies fail

From the frontend directory:

```bash
npm install
```

Check the Node.js version and the project's `package.json`.

### Frontend cannot reach the API

Verify:

1. The backend is running.
2. The frontend API base URL uses the correct protocol and port.
3. CORS allows the frontend's exact origin.
4. The local HTTPS certificate is trusted if HTTPS is used.
5. The API is not blocked by a firewall.

### HTTPS certificate problems

For local development, trust the ASP.NET Core development certificate:

```bash
dotnet dev-certs https --trust
```

Restart the browser and API if necessary.

### Access denied

Some process, service, startup, and system-information operations require elevated permissions. Run the backend with the minimum required privileges and verify the current account's permissions.

### Missing metric or zero value

A metric may be unavailable because:

- The operating system does not expose it through the selected interface.
- The required driver or performance counter is unavailable.
- The process lacks permission.
- The collector has not completed its first valid sample.
- The hardware does not support the metric.

An unavailable value should not automatically be interpreted as zero usage.

### Linux-specific issue

Check the Linux distribution, user permissions, required system interfaces, target framework, and dependency-injection registration for the Linux implementation.

---

## Known Limitations

- Metric availability differs between Windows and Linux.
- GPU monitoring depends on drivers and hardware support.
- Some hardware memory values may be estimates or unavailable through generic APIs.
- Per-process disk and network metrics may not be available on every platform.
- Some process and service actions require elevated permissions.
- Startup mechanisms differ between operating systems.
- Application history is Windows-specific in the current design.
- In-memory performance history is not permanent storage.
- Measurements may differ from native operating-system tools because of sampling and accounting differences.
- A successful API response does not guarantee that every optional metric is available.

---

## Development Guidelines

When adding features:

1. Define or update the shared Application interface when a feature is shared.
2. Define consistent DTOs for the API response.
3. Implement operating-system-specific behavior in Infrastructure.
4. Register the correct implementation through dependency injection.
5. Keep controllers focused on HTTP concerns.
6. Keep operating-system-specific logic out of the frontend.
7. Handle unavailable values and permission errors explicitly.
8. Dispose native resources and performance counters.
9. Respect cancellation tokens in asynchronous operations.
10. Validate the feature on each operating system it claims to support.

---

## Future Improvements

Potential areas for further development:

- More complete Windows/Linux feature parity.
- Stronger automated unit and integration test coverage.
- More detailed GPU monitoring using suitable native graphics APIs.
- More accurate per-process disk and network measurements.
- Persistent historical performance storage.
- Authentication and authorization for management operations.
- Improved multi-adapter GPU support.
- More detailed structured logging.
- Automated build and release workflows.
- Expanded API documentation and examples.

These are possible improvements, not claims that the features are already implemented.

---

## Contributing

Contributions are welcome.

1. Fork the repository.
2. Create a feature branch.
3. Make the change in the appropriate architectural layer.
4. Keep API contracts and frontend types consistent.
5. Build and test the solution.
6. Validate platform-specific behavior.
7. Submit a pull request describing the change and its test results.

---

## License

No license has been specified here. Add a `LICENSE` file to the repository before granting others explicit permission to reuse, modify, or distribute the project.

---

## Project Information

| Field | Value |
|---|---|
| Project | System Monitor |
| Category | System Monitoring and Management |
| Frontend | Next.js, React, TypeScript |
| Backend | C#, ASP.NET Core Web API |
| Framework | .NET 10 |
| Architecture | Clean Architecture |
| Platforms | Windows and Linux |
| Repository | https://github.com/huzaifa0530/task_manager |

Inspired by the system monitoring and process management capabilities of Windows Task Manager and other operating-system monitoring utilities.
