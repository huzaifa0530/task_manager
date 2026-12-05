
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;

namespace WindowsSystemManager.Infrastructure.Services.Window.Processes.User;

public sealed class ProcessUserMonitor
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenQuery = 0x0008;
    private const int TokenUser = 1;
    private const int ErrorInsufficientBuffer = 122;
    private readonly ConcurrentDictionary<int, CacheEntry> _cache = new();

    public string GetProcessUserName(int processId, DateTime processStartTime)
    {
        if (_cache.TryGetValue(processId, out var cached) &&
            cached.StartTime == processStartTime)
            return cached.UserName;

        string userName = GetUserNameFromWindows(processId);
        _cache[processId] = new CacheEntry(processStartTime, userName);
        return userName;
    }

    public uint? GetProcessSessionId(int processId)
    {
        return ProcessIdToSessionId((uint)processId, out uint sessionId)
            ? sessionId
            : null;
    }

    public Dictionary<uint, string> GetSessionStatuses()
    {
        var statuses = new Dictionary<uint, string>();

        if (!WTSEnumerateSessions(
                IntPtr.Zero, 0, 1,
                out IntPtr sessionBuffer,
                out int sessionCount))
            return statuses;

        try
        {
            int size = Marshal.SizeOf<WTS_SESSION_INFO>();

            for (int i = 0; i < sessionCount; i++)
            {
                IntPtr current = IntPtr.Add(sessionBuffer, i * size);
                var session = Marshal.PtrToStructure<WTS_SESSION_INFO>(current);

                string status = session.State switch
                {
                    WTS_CONNECTSTATE_CLASS.WTSActive => "Active",
                    WTS_CONNECTSTATE_CLASS.WTSDisconnected => "Disconnected",
                    _ => "Other"
                };

                statuses[session.SessionId] = status;
            }
        }
        finally
        {
            WTSFreeMemory(sessionBuffer);
        }

        return statuses;
    }

    private static string GetUserNameFromWindows(int processId)
    {
        IntPtr processHandle = IntPtr.Zero;
        IntPtr tokenHandle = IntPtr.Zero;
        IntPtr tokenInformation = IntPtr.Zero;

        try
        {
            processHandle = OpenProcess(
                ProcessQueryLimitedInformation,
                false,
                processId);

            if (processHandle == IntPtr.Zero)
                return "Unavailable";

            if (!OpenProcessToken(processHandle, TokenQuery, out tokenHandle))
                return "Unavailable";

            GetTokenInformation(
                tokenHandle,
                TokenUser,
                IntPtr.Zero,
                0,
                out uint requiredSize);

            if (requiredSize == 0 ||
                Marshal.GetLastWin32Error() != ErrorInsufficientBuffer)
                return "Unavailable";

            tokenInformation = Marshal.AllocHGlobal((int)requiredSize);

            if (!GetTokenInformation(
                    tokenHandle,
                    TokenUser,
                    tokenInformation,
                    requiredSize,
                    out _))
                return "Unavailable";

            TOKEN_USER tokenUser =
                Marshal.PtrToStructure<TOKEN_USER>(tokenInformation);

            uint nameLength = 0;
            uint domainLength = 0;

            LookupAccountSid(
                null,
                tokenUser.User.Sid,
                null,
                ref nameLength,
                null,
                ref domainLength,
                out _);

            if (Marshal.GetLastWin32Error() != ErrorInsufficientBuffer)
                return "Unavailable";

            var accountName = new StringBuilder((int)nameLength);
            var domainName = new StringBuilder(Math.Max(1, (int)domainLength));

            if (!LookupAccountSid(
                    null,
                    tokenUser.User.Sid,
                    accountName,
                    ref nameLength,
                    domainName,
                    ref domainLength,
                    out _))
                return "Unavailable";

            return accountName.ToString();
        }
        catch
        {
            return "Unavailable";
        }
        finally
        {
            if (tokenInformation != IntPtr.Zero)
                Marshal.FreeHGlobal(tokenInformation);

            if (tokenHandle != IntPtr.Zero)
                CloseHandle(tokenHandle);

            if (processHandle != IntPtr.Zero)
                CloseHandle(processHandle);
        }
    }

    public void RemoveExitedProcesses(HashSet<int> activeProcessIds)
    {
        foreach (int processId in _cache.Keys)
        {
            if (!activeProcessIds.Contains(processId))
                _cache.TryRemove(processId, out _);
        }
    }

    private sealed record CacheEntry(DateTime StartTime, string UserName);

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_USER
    {
        public SID_AND_ATTRIBUTES User;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SID_AND_ATTRIBUTES
    {
        public IntPtr Sid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WTS_SESSION_INFO
    {
        public uint SessionId;
        public IntPtr WinStationName;
        public WTS_CONNECTSTATE_CLASS State;
    }

    private enum WTS_CONNECTSTATE_CLASS
    {
        WTSActive,
        WTSConnected,
        WTSConnectQuery,
        WTSShadow,
        WTSDisconnected,
        WTSIdle,
        WTSListen,
        WTSReset,
        WTSDown,
        WTSInit
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(
        uint desiredAccess,
        bool inheritHandle,
        int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ProcessIdToSessionId(
        uint processId,
        out uint sessionId);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(
        IntPtr processHandle,
        uint desiredAccess,
        out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(
        IntPtr tokenHandle,
        int tokenInformationClass,
        IntPtr tokenInformation,
        uint tokenInformationLength,
        out uint returnLength);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool LookupAccountSid(
        string? systemName,
        IntPtr sid,
        StringBuilder? name,
        ref uint nameLength,
        StringBuilder? referencedDomainName,
        ref uint referencedDomainNameLength,
        out int use);

    [DllImport("wtsapi32.dll", EntryPoint = "WTSEnumerateSessionsW", SetLastError = true)]
    private static extern bool WTSEnumerateSessions(
        IntPtr server,
        int reserved,
        int version,
        out IntPtr sessionInfo,
        out int count);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
}
