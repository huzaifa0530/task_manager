using System.Buffers.Binary;

namespace WindowsSystemManager.Infrastructure.Services.Linux.Performance.Memory;

public sealed record LinuxMemoryHardwareInfo(
    int SpeedMHz,
    int ConfiguredSpeedMHz,
    int SlotsUsed,
    int TotalSlots,
    string FormFactor,
    long InstalledBytes);

public sealed class LinuxMemoryHardwareInfoService
{
    private const string DmiTablePath = "/sys/firmware/dmi/tables/DMI";

    private static readonly LinuxMemoryHardwareInfo Unavailable =
        new(0, 0, 0, 0, "Unknown", 0);

    private readonly Lazy<LinuxMemoryHardwareInfo> _info = new(Read);

    public LinuxMemoryHardwareInfo GetInfo() => _info.Value;

    private static LinuxMemoryHardwareInfo Read()
    {
        byte[] table;

        try { table = File.ReadAllBytes(DmiTablePath); }
        catch (IOException) { return Unavailable; }
        catch (UnauthorizedAccessException) { return Unavailable; }

        int total = 0, used = 0, speed = 0, configured = 0;
        string formFactor = "Unknown";
        long installed = 0;
        int offset = 0;

        while (offset + 4 <= table.Length)
        {
            byte type = table[offset];
            int length = table[offset + 1];

            if (length < 4 || type == 127)
                break;

            if (type == 17 && offset + length <= table.Length)
            {
                total++;
                long size = ReadSizeBytes(table, offset, length);

                if (size > 0)
                {
                    used++;
                    installed += size;

                    if (formFactor == "Unknown" && length >= 0x0F)
                        formFactor = MapFormFactor(table[offset + 0x0E]);

                    if (length >= 0x17)
                        speed = Math.Max(speed, Clean(ReadWord(table, offset + 0x15)));

                    if (length >= 0x22)
                        configured = Math.Max(configured, Clean(ReadWord(table, offset + 0x20)));
                }
            }

            int next = offset + length;

            while (next + 1 < table.Length && !(table[next] == 0 && table[next + 1] == 0))
                next++;

            offset = next + 2;
        }

        return new LinuxMemoryHardwareInfo(speed, configured, used, total, formFactor, installed);
    }

    private static long ReadSizeBytes(byte[] t, int o, int length)
    {
        if (length < 0x0E) return 0;

        int raw = ReadWord(t, o + 0x0C);

        if (raw == 0 || raw == 0xFFFF) return 0;

        if (raw == 0x7FFF)
        {
            if (length < 0x20) return 0;

            uint extendedMb = BinaryPrimitives.ReadUInt32LittleEndian(t.AsSpan(o + 0x1C)) & 0x7FFFFFFF;
            return (long)extendedMb * 1024 * 1024;
        }

        return (raw & 0x8000) != 0
            ? (long)(raw & 0x7FFF) * 1024
            : (long)raw * 1024 * 1024;
    }

    private static int ReadWord(byte[] t, int o) =>
        BinaryPrimitives.ReadUInt16LittleEndian(t.AsSpan(o));

    private static int Clean(int speed) => speed == 0xFFFF ? 0 : speed;

    private static string MapFormFactor(byte value) => value switch
    {
        3 => "SIMM",
        9 => "DIMM",
        12 => "RIMM",
        13 => "SODIMM",
        14 => "SRIMM",
        15 => "FB-DIMM",
        16 => "Die",
        _ => "Unknown"
    };
}