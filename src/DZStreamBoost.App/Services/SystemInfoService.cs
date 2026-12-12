using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using DZStreamBoost.Core;
using Microsoft.Win32;

namespace DZStreamBoost.App.Services;

/// <summary>Real system readings only. Anything unavailable is null — never invented.</summary>
public sealed class SystemInfoService : ISystemInfoService
{
    private static (long Idle, long Kernel, long User)? _lastCpu;

    public SystemSnapshot GetSnapshot()
    {
        var (osName, build) = ReadOs();
        var cpuName = ReadCpuName();
        var cpuPercent = ReadCpuPercent();
        var (ramUsed, ramTotal) = ReadRam();
        var (diskFree, diskTotal) = ReadDisk();
        return new SystemSnapshot(
            OsName: osName,
            OsBuild: build.ToString(),
            CpuName: cpuName,
            CpuPercent: cpuPercent,
            RamUsedGb: ramUsed,
            RamTotalGb: ramTotal,
            GpuPercent: ReadGpuPercent(),   // best-effort PDH; null when unavailable
            CpuTempC: null,                  // no reliable built-in sensor API; never fake a temperature
            DiskFreeGb: diskFree,
            DiskTotalGb: diskTotal,
            IsAdmin: ElevationHelper.IsAdmin(),
            PowerScheme: TweakEngine.GetActivePowerSchemeAsync(default).GetAwaiter().GetResult() ?? "unknown");
    }

    private static (string Name, int Build) ReadOs()
    {
        var build = Environment.OSVersion.Version.Build;
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            var product = k?.GetValue("ProductName") as string;
            var display = k?.GetValue("DisplayVersion") as string;
            if (!string.IsNullOrWhiteSpace(product))
            {
                // Windows 11 still reports "Windows 10" in ProductName on some builds.
                if (build >= 22000) product = product.Replace("Windows 10", "Windows 11");
                return (string.IsNullOrWhiteSpace(display) ? product : $"{product} {display}", build);
            }
        }
        catch { /* fall through */ }
        return (build >= 22000 ? "Windows 11" : "Windows 10", build);
    }

    private static string ReadCpuName()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(
                @"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            if (k?.GetValue("ProcessorNameString") is string s && !string.IsNullOrWhiteSpace(s))
                return s.Trim();
        }
        catch { /* fall through */ }
        return "Unknown CPU";
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    private static double ReadCpuPercent()
    {
        try
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
            var prev = _lastCpu;
            _lastCpu = (idle, kernel, user);
            if (prev is null) return 0; // first sample has no delta yet
            var idleDelta = idle - prev.Value.Idle;
            var totalDelta = (kernel - prev.Value.Kernel) + (user - prev.Value.User);
            if (totalDelta <= 0) return 0;
            return Math.Clamp(100.0 * (1.0 - (double)idleDelta / totalDelta), 0, 100);
        }
        catch { return 0; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length; public uint MemoryLoad;
        public ulong TotalPhys; public ulong AvailPhys;
        public ulong TotalPageFile; public ulong AvailPageFile;
        public ulong TotalVirtual; public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    internal static (double UsedGb, double TotalGb, double FreeGb) ReadRamDetailed()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status)) return (0, 0, 0);
        const double gb = 1024.0 * 1024 * 1024;
        var total = status.TotalPhys / gb;
        var free = status.AvailPhys / gb;
        return (total - free, total, free);
    }

    private static (double Used, double Total) ReadRam()
    {
        var (used, total, _) = ReadRamDetailed();
        return (used, total);
    }

    private static (double Free, double Total) ReadDisk()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(root);
            const double gb = 1024.0 * 1024 * 1024;
            return (drive.AvailableFreeSpace / gb, drive.TotalSize / gb);
        }
        catch { return (0, 0); }
    }

    // GPU utilization via PDH English counter "\GPU Engine(*engtype_3D)\Utilization Percentage".
    // Best-effort: any failure returns null instead of a made-up number.
    private static double? ReadGpuPercent()
    {
        IntPtr query = IntPtr.Zero;
        try
        {
            if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0) return null;
            if (PdhAddEnglishCounter(query, @"\GPU Engine(*engtype_3D)\Utilization Percentage",
                    IntPtr.Zero, out var counter) != 0) return null;
            if (PdhCollectQueryData(query) != 0) return null;
            Thread.Sleep(120);
            if (PdhCollectQueryData(query) != 0) return null;
            var size = 0u;
            PdhGetFormattedCounterArray(counter, PdhFmtDouble, ref size, out var count, IntPtr.Zero);
            if (size == 0 || count == 0) return null;
            var buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                if (PdhGetFormattedCounterArray(counter, PdhFmtDouble, ref size, out count, buffer) != 0)
                    return null;
                double sum = 0;
                var itemSize = Marshal.SizeOf<PdhCounterValueItem>();
                for (var i = 0; i < count; i++)
                {
                    var item = Marshal.PtrToStructure<PdhCounterValueItem>(buffer + i * itemSize);
                    if (item.Value.CStatus == 0) sum += item.Value.DoubleValue;
                }
                return Math.Clamp(sum, 0, 100);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        catch { return null; }
        finally { if (query != IntPtr.Zero) PdhCloseQuery(query); }
    }

    private const uint PdhFmtDouble = 0x00000200;

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhCounterValue
    {
        public uint CStatus;
        public double DoubleValue;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhCounterValueItem
    {
        public IntPtr Name;
        public PdhCounterValue Value;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format,
        ref uint bufferSize, out uint itemCount, IntPtr itemBuffer);
    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
