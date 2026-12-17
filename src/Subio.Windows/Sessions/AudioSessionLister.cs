using System.Diagnostics;
using System.Runtime.InteropServices;
using Subio.Windows.Interop;
using static Subio.Windows.Interop.CoreAudioConstants;

namespace Subio.Windows.Sessions;

/// <param name="ProcessId">PID gốc của app (ví dụ tiến trình chrome.exe cha), dùng để bắt tiếng cả cây tiến trình.</param>
/// <param name="IsPlaying">Có ít nhất một phiên âm thanh đang phát.</param>
public sealed record AudioApp(int ProcessId, string Name, string? ExePath, bool IsPlaying);

/// <summary>
/// Liệt kê các app có phiên âm thanh trên các loa đang bật (IAudioSessionManager2).
/// Gộp tiến trình con vào tiến trình gốc cùng tên exe (Chrome, Edge phát tiếng từ tiến trình con).
/// </summary>
public static class AudioSessionLister
{
    public static IReadOnlyList<AudioApp> List()
    {
        var sessionPids = new Dictionary<uint, bool>(); // pid -> đang phát
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        try
        {
            if (enumerator.EnumAudioEndpoints(EDataFlow.Render, DEVICE_STATE_ACTIVE, out var devices) < 0) return [];
            devices.GetCount(out uint deviceCount);
            for (uint d = 0; d < deviceCount; d++)
            {
                if (devices.Item(d, out var device) < 0) continue;
                CollectSessions(device, sessionPids);
                Marshal.ReleaseComObject(device);
            }
            Marshal.ReleaseComObject(devices);
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }

        var tree = ProcessTree.Snapshot();
        var apps = new Dictionary<uint, AudioApp>();
        foreach (var (pid, playing) in sessionPids)
        {
            uint root = tree.FindRoot(pid);
            string? exe = ProcessTree.GetExePath(root) ?? ProcessTree.GetExePath(pid);
            string name = DisplayName(exe, tree.GetExeName(root) ?? $"PID {root}");
            if (apps.TryGetValue(root, out var existing))
                apps[root] = existing with { IsPlaying = existing.IsPlaying || playing };
            else
                apps[root] = new AudioApp((int)root, name, exe, playing);
        }

        return apps.Values
            .OrderByDescending(a => a.IsPlaying)
            .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static void CollectSessions(IMMDevice device, Dictionary<uint, bool> sessionPids)
    {
        Guid iid = IID_IAudioSessionManager2;
        if (device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out object managerObj) < 0) return;
        var manager = (IAudioSessionManager2)managerObj;
        try
        {
            if (manager.GetSessionEnumerator(out var sessions) < 0) return;
            sessions.GetCount(out int count);
            for (int i = 0; i < count; i++)
            {
                if (sessions.GetSession(i, out object sessionObj) < 0) continue;
                if (sessionObj is IAudioSessionControl2 session)
                {
                    bool isSystem = session.IsSystemSoundsSession() == 0; // S_OK = phiên âm thanh hệ thống
                    session.GetState(out var state);
                    session.GetProcessId(out uint pid);
                    if (!isSystem && pid != 0 && state != AudioSessionState.Expired)
                    {
                        bool playing = state == AudioSessionState.Active;
                        sessionPids[pid] = sessionPids.TryGetValue(pid, out bool p) ? p || playing : playing;
                    }
                }
                Marshal.ReleaseComObject(sessionObj);
            }
            Marshal.ReleaseComObject(sessions);
        }
        finally
        {
            Marshal.ReleaseComObject(manager);
        }
    }

    private static string DisplayName(string? exePath, string fallback)
    {
        if (exePath is not null)
        {
            try
            {
                var description = FileVersionInfo.GetVersionInfo(exePath).FileDescription;
                if (!string.IsNullOrWhiteSpace(description)) return description.Trim();
            }
            catch (Exception)
            {
                // Không đọc được thông tin file: dùng tên exe.
            }
        }
        return Path.GetFileNameWithoutExtension(fallback);
    }
}
