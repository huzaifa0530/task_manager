using System.Collections.Concurrent;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Hosting;
namespace WindowsSystemManager.Infrastructure.Services.Window.Performance.Netwrok;

public sealed class WifiMonitor : BackgroundService
{
    private readonly object _lock = new();
    private readonly Queue<WifiThroughputSample> _history = new();
    private WifiPerformanceSnapshot _current = new();
    private long? _previousBytesSent;
    private long? _previousBytesReceived;
    private DateTime _previousSampleTime;
    private string? _previousAdapterId;
    public WifiPerformanceSnapshot GetCurrent()
    {
        lock (_lock)
        {
            return new WifiPerformanceSnapshot
            {
                AdapterName = _current.AdapterName,
                AdapterModel = _current.AdapterModel,
                SSID = _current.SSID,
                ConnectionType = _current.ConnectionType,
                IPv4 = _current.IPv4,
                IPv6 = _current.IPv6,
                SignalStrength = _current.SignalStrength,
                SendKbps = _current.SendKbps,
                ReceiveKbps = _current.ReceiveKbps,
                History = _history.ToList()
            };
        }
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            Collect();
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
    private void Collect()
    {
        try
        {
      var adapters = NetworkInterface.GetAllNetworkInterfaces()
                .Where(x => x.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                .ToList();
         var adapter = adapters.FirstOrDefault(x => x.OperationalStatus == OperationalStatus.Up);
          if (adapter == null)
            {
                lock (_lock)
                {
                    _previousBytesSent = null;
                    _previousBytesReceived = null;
                    _previousAdapterId = null;
                    _current = new WifiPerformanceSnapshot
                    {
                        AdapterName = adapters.FirstOrDefault()?.Name ?? "Unavailable",
                        AdapterModel = adapters.FirstOrDefault()?.Description ?? "Unavailable"
                    };
                    AddHistory(0, 0);
                }
                return;
            }
            var statistics = adapter.GetIPStatistics();
            long bytesSent = statistics.BytesSent;
            long bytesReceived = statistics.BytesReceived;
            DateTime now = DateTime.UtcNow;
            double sendKbps = 0;
            double receiveKbps = 0;
            lock (_lock)
            {
                if (_previousAdapterId == adapter.Id && _previousBytesSent.HasValue && _previousBytesReceived.HasValue)
                {
                    double elapsed = (now - _previousSampleTime).TotalSeconds;
                    if (elapsed > 0 && bytesSent >= _previousBytesSent.Value && bytesReceived >= _previousBytesReceived.Value)
                    {
                        sendKbps = (bytesSent - _previousBytesSent.Value) * 8d / elapsed / 1000d;
                        receiveKbps = (bytesReceived - _previousBytesReceived.Value) * 8d / elapsed / 1000d;
                    }
                }
                _previousBytesSent = bytesSent;
                _previousBytesReceived = bytesReceived;
                _previousSampleTime = now;
                _previousAdapterId = adapter.Id;
                WifiConnectionInfo? connection = GetConnectionInfo(adapter.Id);
                var addresses = adapter.GetIPProperties().UnicastAddresses;
                _current = new WifiPerformanceSnapshot
                {
                    AdapterName = adapter.Name,
                    AdapterModel = adapter.Description,
                    SSID = connection?.SSID,
                    ConnectionType = connection?.ConnectionType,
                    IPv4 = addresses.FirstOrDefault(x => x.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)?.Address.ToString(),
                    IPv6 = addresses.FirstOrDefault(x => x.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)?.Address.ToString(),
                    SignalStrength = connection?.SignalStrength,
                    SendKbps = Math.Round(sendKbps, 2),
                    ReceiveKbps = Math.Round(receiveKbps, 2)
                };
                AddHistory(sendKbps, receiveKbps);
            }
        }
        catch
        {
            lock (_lock)
            {
                AddHistory(0, 0);
            }
        }
    }
    private void AddHistory(double sendKbps, double receiveKbps)
    {
        _history.Enqueue(new WifiThroughputSample
        {
            Timestamp = DateTime.UtcNow,
            SendKbps = Math.Round(sendKbps, 2),
            ReceiveKbps = Math.Round(receiveKbps, 2)
        });
        while (_history.Count > 60)
            _history.Dequeue();
    }
    private static WifiConnectionInfo? GetConnectionInfo(string adapterId)
    {
        IntPtr clientHandle = IntPtr.Zero;
        IntPtr interfaceList = IntPtr.Zero;
        IntPtr connectionData = IntPtr.Zero;
        try
        {
            if (!Guid.TryParse(adapterId, out Guid adapterGuid))
                return null;
            uint result = WlanOpenHandle(2, IntPtr.Zero, out _, out clientHandle);
            if (result != 0)
                return null;
            result = WlanEnumInterfaces(clientHandle, IntPtr.Zero, out interfaceList);
            if (result != 0)
                return null;
            var header = Marshal.PtrToStructure<WlanInterfaceInfoListHeader>(interfaceList);
            int itemSize = Marshal.SizeOf<WlanInterfaceInfo>();
            for (int i = 0; i < header.NumberOfItems; i++)
            {
                IntPtr itemPointer = IntPtr.Add(interfaceList, Marshal.SizeOf<WlanInterfaceInfoListHeader>() + i * itemSize);
                var item = Marshal.PtrToStructure<WlanInterfaceInfo>(itemPointer);
                if (item.InterfaceGuid != adapterGuid)
                    continue;
                result = WlanQueryInterface(clientHandle, ref adapterGuid, WlanInterfaceOpcode.CurrentConnection, IntPtr.Zero, out _, out connectionData, out _);
                if (result != 0 || connectionData == IntPtr.Zero)
                    return null;
                var connection = Marshal.PtrToStructure<WlanConnectionAttributes>(connectionData);
                int ssidLength = (int)Math.Min(connection.Association.Ssid.Length, 32);
                string ssid = ssidLength > 0
                    ? Encoding.UTF8.GetString(connection.Association.Ssid.Bytes, 0, ssidLength)
                    : string.Empty;
                return new WifiConnectionInfo
                {
                    SSID = string.IsNullOrWhiteSpace(ssid) ? null : ssid,
                    ConnectionType = GetConnectionType(connection.Association.PhyType),
                    SignalStrength = (int)Math.Min(connection.Association.SignalQuality, 100)
                };
            }
        }
        catch
        {
            return null;
        }
        finally
        {
            if (connectionData != IntPtr.Zero)
                WlanFreeMemory(connectionData);
            if (interfaceList != IntPtr.Zero)
                WlanFreeMemory(interfaceList);
            if (clientHandle != IntPtr.Zero)
                WlanCloseHandle(clientHandle, IntPtr.Zero);
        }
        return null;
    }
    private static string? GetConnectionType(uint phyType)
    {
        return phyType switch
        {
            1 => "802.11 FHSS",
            2 => "802.11b",
            3 => "802.11 IR",
            4 => "802.11a",
            5 => "802.11b",
            6 => "802.11g",
            7 => "802.11n",
            8 => "802.11ac",
            9 => "802.11ad",
            10 => "802.11ax",
            11 => "802.11be",
            _ => $"Unknown PHY ({phyType})"
        };
    }
    private enum WlanInterfaceOpcode
    {
        CurrentConnection = 7
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct WlanInterfaceInfoListHeader
    {
        public int NumberOfItems;
        public int Index;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WlanInterfaceInfo
    {
        public Guid InterfaceGuid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Description;
        public int State;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Dot11Ssid
    {
        public uint Length;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] Bytes;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Dot11MacAddress
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
        public byte[] Address;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct WlanAssociationAttributes
    {
        public Dot11Ssid Ssid;
        public int BssType;
        public Dot11MacAddress Bssid;
        public uint PhyType;
        public uint PhyIndex;
        public uint SignalQuality;
        public uint ReceiveRate;
        public uint TransmitRate;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct WlanSecurityAttributes
    {
        [MarshalAs(UnmanagedType.Bool)]
        public bool SecurityEnabled;
        [MarshalAs(UnmanagedType.Bool)]
        public bool OneXEnabled;
        public int AuthenticationAlgorithm;
        public int CipherAlgorithm;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WlanConnectionAttributes
    {
        public int State;
        public int ConnectionMode;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string ProfileName;
        public WlanAssociationAttributes Association;
        public WlanSecurityAttributes Security;
    }
    private sealed class WifiConnectionInfo
    {
        public string? SSID { get; set; }
        public string? ConnectionType { get; set; }
        public int? SignalStrength { get; set; }
    }
    [DllImport("wlanapi.dll")]
    private static extern uint WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr clientHandle);
    [DllImport("wlanapi.dll")]
    private static extern uint WlanCloseHandle(IntPtr clientHandle, IntPtr reserved);
    [DllImport("wlanapi.dll")]
    private static extern uint WlanEnumInterfaces(IntPtr clientHandle, IntPtr reserved, out IntPtr interfaceList);
    [DllImport("wlanapi.dll")]
    private static extern uint WlanQueryInterface(IntPtr clientHandle, ref Guid interfaceGuid, WlanInterfaceOpcode opcode, IntPtr reserved, out uint dataSize, out IntPtr data, out int valueType);
    [DllImport("wlanapi.dll")]
    private static extern void WlanFreeMemory(IntPtr memory);
}
public sealed class WifiPerformanceSnapshot
{
    public string AdapterName { get; set; } = "Unavailable";
    public string AdapterModel { get; set; } = "Unavailable";
    public string? SSID { get; set; }
    public string? ConnectionType { get; set; }
    public string? IPv4 { get; set; }
    public string? IPv6 { get; set; }
    public int? SignalStrength { get; set; }
    public double SendKbps { get; set; }
    public double ReceiveKbps { get; set; }
    public List<WifiThroughputSample> History { get; set; } = new();
}
public sealed class WifiThroughputSample
{
    public DateTime Timestamp { get; set; }
    public double SendKbps { get; set; }
    public double ReceiveKbps { get; set; }
}