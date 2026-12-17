using System.Runtime.InteropServices;
using Subio.Windows.Interop;

namespace Subio.Windows.Sessions;

/// <summary>Ảnh chụp danh sách tiến trình: PID → (PID cha, tên exe).</summary>
internal sealed class ProcessTree
{
    private readonly Dictionary<uint, (uint Parent, string Exe)> _entries;

    private ProcessTree(Dictionary<uint, (uint Parent, string Exe)> entries) => _entries = entries;

    public static ProcessTree Snapshot()
    {
        var entries = new Dictionary<uint, (uint, string)>();
        IntPtr snapshot = NativeMethods.CreateToolhelp32Snapshot(NativeMethods.TH32CS_SNAPPROCESS, 0);
        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1)) return new ProcessTree(entries);
        try
        {
            var entry = new NativeMethods.ProcessEntry32W { dwSize = (uint)Marshal.SizeOf<NativeMethods.ProcessEntry32W>() };
            if (NativeMethods.Process32FirstW(snapshot, ref entry))
            {
                do entries[entry.th32ProcessID] = (entry.th32ParentProcessID, entry.szExeFile);
                while (NativeMethods.Process32NextW(snapshot, ref entry));
            }
        }
        finally
        {
            NativeMethods.CloseHandle(snapshot);
        }
        return new ProcessTree(entries);
    }

    public string? GetExeName(uint pid) => _entries.TryGetValue(pid, out var e) ? e.Exe : null;

    /// <summary>Đi ngược lên cha chừng nào cha còn cùng tên exe.</summary>
    public uint FindRoot(uint pid)
    {
        uint current = pid;
        for (int depth = 0; depth < 16; depth++)
        {
            if (!_entries.TryGetValue(current, out var me)) break;
            if (!_entries.TryGetValue(me.Parent, out var parent)) break;
            if (!string.Equals(parent.Exe, me.Exe, StringComparison.OrdinalIgnoreCase)) break;
            current = me.Parent;
        }
        return current;
    }

    public static string? GetExePath(uint pid)
    {
        IntPtr handle = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var buffer = new char[1024];
            uint size = (uint)buffer.Length;
            return NativeMethods.QueryFullProcessImageNameW(handle, 0, buffer, ref size) ? new string(buffer, 0, (int)size) : null;
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }
    }
}
