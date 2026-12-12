using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Services;

/// <summary>
/// Real RAM cleaner — measured before/after, no fake "freed X GB" claims:
/// standby-list purge (NtSetSystemInformation/MemoryPurgeStandbyList),
/// working-set trim (EmptyWorkingSet), and user-chosen close/suspend.
/// Standby size via NtQuerySystemInformation(SystemMemoryListInformation), best-effort.
/// </summary>
public sealed class RamService : IRamService
{
    public RamSnapshot GetSnapshot()
    {
        var (used, total, free) = SystemInfoService.ReadRamDetailed();
        var top = new List<ProcessRam>();
        foreach (var p in Process.GetProcesses())
        {
            try { top.Add(new ProcessRam(p.Id, p.ProcessName, p.WorkingSet64 / 1024.0 / 1024.0)); }
            catch { /* process exited / access denied */ }
            finally { p.Dispose(); }
        }
        return new RamSnapshot(total, used, free, ReadStandbyGb(),
            top.OrderByDescending(t => t.WorkingSetMb).Take(15).ToList());
    }

    public async Task<RamCleanResult> CleanAsync(bool purgeStandby, bool trimWorkingSets,
        IEnumerable<int> closePids, IEnumerable<int> suspendPids, CancellationToken ct = default)
    {
        var before = SystemInfoService.ReadRamDetailed().UsedGb;
        var notes = new List<string>();

        foreach (var pid in closePids)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var p = Process.GetProcessById(pid);
                if (!p.CloseMainWindow()) p.Kill();
                notes.Add($"closed {p.ProcessName} ({pid})");
            }
            catch (Exception ex) { notes.Add($"close {pid} failed: {ex.Message}"); }
        }

        foreach (var pid in suspendPids)
        {
            ct.ThrowIfCancellationRequested();
            var handle = OpenProcess(ProcessSuspendResume, false, pid);
            if (handle == IntPtr.Zero) { notes.Add($"suspend {pid} failed (access denied)"); continue; }
            try
            {
                var status = NtSuspendProcess(handle);
                notes.Add(status == 0 ? $"suspended pid {pid}" : $"suspend {pid} failed (NTSTATUS 0x{status:X8})");
            }
            finally { CloseHandle(handle); }
        }

        if (trimWorkingSets)
        {
            var trimmed = 0;
            foreach (var p in Process.GetProcesses())
            {
                ct.ThrowIfCancellationRequested();
                try { if (EmptyWorkingSet(p.Handle)) trimmed++; }
                catch { /* protected process */ }
                finally { p.Dispose(); }
            }
            notes.Add($"working sets trimmed for {trimmed} processes");
        }

        if (purgeStandby)
        {
            if (!EnablePrivilege("SeProfileSingleProcessPrivilege"))
                notes.Add("standby purge needs administrator rights (SeProfileSingleProcessPrivilege unavailable)");
            else
            {
                var command = MemoryPurgeStandbyList;
                var status = NtSetSystemInformation(SystemMemoryListInformation,
                    ref command, sizeof(int));
                notes.Add(status == 0
                    ? "standby list purged"
                    : $"standby purge failed (NTSTATUS 0x{status:X8}) — administrator rights are usually required");
            }
        }

        await Task.Delay(600, ct).ConfigureAwait(false); // let the OS settle before measuring
        var after = SystemInfoService.ReadRamDetailed().UsedGb;
        var message = $"RAM used before {before:0.00} GB, after {after:0.00} GB " +
                      $"(difference {before - after:+0.00;-0.00;0.00} GB, measured). " +
                      string.Join("; ", notes) + ".";
        AppLog.Info("RAM clean: " + message);
        return new RamCleanResult(true, message, before, after);
    }

    // ---------- native ----------

    private const int SystemMemoryListInformation = 0x50;
    private const int MemoryPurgeStandbyList = 4;
    private const uint ProcessSuspendResume = 0x0800;

    [DllImport("ntdll.dll")]
    private static extern int NtSetSystemInformation(int infoClass, ref int info, int length);
    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int infoClass, IntPtr info, int length, out int returnLength);
    [DllImport("ntdll.dll")]
    private static extern int NtSuspendProcess(IntPtr processHandle);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool EmptyWorkingSet(IntPtr process);

    private static double ReadStandbyGb()
    {
        // SYSTEM_MEMORY_LIST_INFORMATION: 8 ULONG_PTR page counts; standby pages are
        // PageCountByPriority[0..7] after ZeroPageCount, FreePageCount, ModifiedPageCount.
        var size = IntPtr.Size * 16;
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            if (NtQuerySystemInformation(SystemMemoryListInformation, buffer, size, out _) != 0)
                return 0; // best-effort; UI shows 0 = unavailable, never invented
            long standbyPages = 0;
            for (var i = 0; i < 8; i++)
                standbyPages += Marshal.ReadIntPtr(buffer, IntPtr.Size * (3 + i)).ToInt64();
            var pageSize = Environment.SystemPageSize;
            return standbyPages * (double)pageSize / 1024 / 1024 / 1024;
        }
        catch { return 0; }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    private static bool EnablePrivilege(string privilege)
    {
        if (!OpenProcessToken(Process.GetCurrentProcess().Handle, TokenAdjustPrivileges | TokenQuery, out var token))
            return false;
        try
        {
            if (!LookupPrivilegeValue(null, privilege, out var luid)) return false;
            var tp = new TokenPrivileges
            {
                PrivilegeCount = 1,
                Luid = luid,
                Attributes = SePrivilegeEnabled,
            };
            return AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero) &&
                   Marshal.GetLastWin32Error() == 0;
        }
        finally { CloseHandle(token); }
    }

    private const uint TokenAdjustPrivileges = 0x0020;
    private const uint TokenQuery = 0x0008;
    private const uint SePrivilegeEnabled = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid { public uint LowPart; public int HighPart; }

    [StructLayout(LayoutKind.Sequential)]
    private struct TokenPrivileges
    {
        public uint PrivilegeCount;
        public Luid Luid;
        public uint Attributes;
    }

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool LookupPrivilegeValue(string? system, string name, out Luid luid);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll,
        ref TokenPrivileges newState, int bufferLength, IntPtr previous, IntPtr returnLength);
}
