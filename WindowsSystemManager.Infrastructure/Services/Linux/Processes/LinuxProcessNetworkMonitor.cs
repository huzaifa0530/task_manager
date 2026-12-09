using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Processes;

public sealed class LinuxProcessNetworkMonitor
{
    private const long SysPidfdOpen = 434;
    private const long SysPidfdGetfd = 438;
    private const int SolTcp = 6;
    private const int TcpInfo = 11;
    private const int TcpInfoBytesAckedOffset = 120;
    private const int TcpInfoBytesReceivedOffset = 128;
    private const int TcpInfoMinimumLength = 136;
    private const int TcpInfoBufferSize = 256;
    private const int ErrorOperationNotPermitted = 1;

    private readonly object _sync = new();
    private readonly Dictionary<SocketKey, SocketSnapshot> _snapshots = new();

    public (double UploadBytesPerSecond, double DownloadBytesPerSecond)
        GetNetworkUsage(int processId, long startTicks)
    {
        if (!OperatingSystem.IsLinux() ||
            (RuntimeInformation.ProcessArchitecture != Architecture.X64 &&
             RuntimeInformation.ProcessArchitecture != Architecture.Arm64))
        {
            return (-1, -1);
        }

        lock (_sync)
        {
            string fdPath = $"/proc/{processId}/fd";
            int pidfd = (int)Syscall(SysPidfdOpen, processId, 0, 0);

            if (pidfd < 0)
                return (-1, -1);

            try
            {
                var currentSockets = new HashSet<SocketKey>();
                DateTime now = DateTime.UtcNow;
                double upload = 0;
                double download = 0;
                bool foundSocket = false;
                bool foundTcpSocket = false;
                bool inspectedSocket = false;   
                bool permissionDenied = false;

                try
                {
                    foreach (string descriptorPath in Directory.EnumerateFiles(fdPath))
                    {
                        string? target;

                        try
                        {
                            target = new FileInfo(descriptorPath).LinkTarget;
                        }
                        catch (IOException)
                        {
                            continue;
                        }
                        catch (UnauthorizedAccessException)
                        {
                            continue;
                        }

                        if (!TryGetSocketInode(target, out ulong inode))
                            continue;

                        foundSocket = true;

                        if (!int.TryParse(
                            Path.GetFileName(descriptorPath),
                            NumberStyles.None,
                            CultureInfo.InvariantCulture,
                            out int descriptor))
                        {
                            continue;
                        }

                        int duplicateFd = (int)Syscall(
                            SysPidfdGetfd, pidfd, descriptor, 0);

                        if (duplicateFd < 0)
                        {
                            if (Marshal.GetLastPInvokeError() ==
                                ErrorOperationNotPermitted)
                            {
                                permissionDenied = true;
                            }

                            continue;
                        }

                        inspectedSocket = true; 

                        try
                        {
                            if (!TryReadTcpInfo(
                                duplicateFd,
                                out ulong bytesAcked,
                                out ulong bytesReceived))
                            {
                                continue;
                            }

                            foundTcpSocket = true;

                            var key = new SocketKey(
                                processId, startTicks, inode);

                            currentSockets.Add(key);

                            if (_snapshots.TryGetValue(
                                key, out SocketSnapshot? previous))
                            {
                                double elapsed =
                                    (now - previous.Timestamp).TotalSeconds;

                                if (elapsed > 0 && elapsed <= 60)
                                {
                                    if (bytesAcked >= previous.BytesAcked)
                                    {
                                        upload +=
                                            (bytesAcked - previous.BytesAcked)
                                            / elapsed;
                                    }

                                    if (bytesReceived >= previous.BytesReceived)
                                    {
                                        download +=
                                            (bytesReceived - previous.BytesReceived)
                                            / elapsed;
                                    }
                                }
                            }

                            _snapshots[key] = new SocketSnapshot(
                                bytesAcked,
                                bytesReceived,
                                now);
                        }
                        finally
                        {
                            Close(duplicateFd);
                        }
                    }
                }
                catch (DirectoryNotFoundException)
                {
                    return (-1, -1);
                }
                catch (UnauthorizedAccessException)
                {
                    return (-1, -1);
                }
                catch (IOException)
                {
                    return (-1, -1);
                }

                if (permissionDenied)
                    return (-1, -1);

                foreach (SocketKey key in _snapshots.Keys.ToList())
                {
                    if (key.ProcessId == processId &&
                        key.StartTicks == startTicks &&
                        !currentSockets.Contains(key))
                    {
                        _snapshots.Remove(key);
                    }
                }

                if (!foundSocket)
                    return (0, 0);

                if (!foundTcpSocket)
                    return inspectedSocket ? (0, 0) : (-1, -1);

                return (
                    Math.Round(upload, 2),
                    Math.Round(download, 2));
            }
            finally
            {
                Close(pidfd);
            }
        }
    }

    public void CleanupInactive(HashSet<int> activeProcessIds)
    {
        lock (_sync)
        {
            foreach (SocketKey key in _snapshots.Keys.ToList())
            {
                if (!activeProcessIds.Contains(key.ProcessId))
                    _snapshots.Remove(key);
            }
        }
    }

    public void RemoveProcess(int processId)
    {
        lock (_sync)
        {
            foreach (SocketKey key in _snapshots.Keys
                .Where(k => k.ProcessId == processId)
                .ToList())
            {
                _snapshots.Remove(key);
            }
        }
    }

    private static bool TryGetSocketInode(
        string? target,
        out ulong inode)
    {
        inode = 0;
        const string prefix = "socket:[";

        if (target is null ||
            !target.StartsWith(prefix, StringComparison.Ordinal) ||
            !target.EndsWith(']'))
        {
            return false;
        }

        string value = target[prefix.Length..^1];

        return ulong.TryParse(
            value,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out inode);
    }

    private static bool TryReadTcpInfo(
        int socketFd,
        out ulong bytesAcked,
        out ulong bytesReceived)
    {
        bytesAcked = 0;
        bytesReceived = 0;

        byte[] buffer = new byte[TcpInfoBufferSize];
        uint length = TcpInfoBufferSize;

        int result = GetSockOpt(
            socketFd,
            SolTcp,
            TcpInfo,
            buffer,
            ref length);

        if (result != 0 || length < TcpInfoMinimumLength)
            return false;

        bytesAcked = BitConverter.ToUInt64(
            buffer, TcpInfoBytesAckedOffset);

        bytesReceived = BitConverter.ToUInt64(
            buffer, TcpInfoBytesReceivedOffset);

        return true;
    }

    [DllImport("libc", EntryPoint = "syscall", SetLastError = true)]
    private static extern long Syscall(
        long number,
        long arg1,
        long arg2,
        long arg3);

    [DllImport("libc", EntryPoint = "getsockopt", SetLastError = true)]
    private static extern int GetSockOpt(
        int socketFd,
        int level,
        int optionName,
        byte[] optionValue,
        ref uint optionLength);

    [DllImport("libc", EntryPoint = "close", SetLastError = true)]
    private static extern int Close(int fd);

    private readonly record struct SocketKey(
        int ProcessId,
        long StartTicks,
        ulong Inode);

    private sealed record SocketSnapshot(
        ulong BytesAcked,
        ulong BytesReceived,
        DateTime Timestamp);
}