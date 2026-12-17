using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.ML.OnnxRuntime;

namespace Subio.Core.Vad;

/// <summary>
/// Buộc nạp onnxruntime đi kèm app (gói NuGet) thay vì bản có sẵn của hệ điều hành.
/// Windows 11 có sẵn C:\Windows\System32\onnxruntime.dll (bản 1.17); nếu nạp nhầm bản đó
/// thì OnnxRuntime 1.23 crash (AccessViolationException) ngay khi tạo SessionOptions.
/// </summary>
internal static class OnnxRuntimeLoader
{
    private static int _installed;

    public static void EnsureBundledLibrary()
    {
        if (Interlocked.Exchange(ref _installed, 1) == 1) return;
        try
        {
            NativeLibrary.SetDllImportResolver(typeof(InferenceSession).Assembly, Resolve);
        }
        catch (InvalidOperationException)
        {
            // Đã có resolver khác cho assembly này; để nguyên.
        }
    }

    private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!libraryName.StartsWith("onnxruntime", StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;

        string? rid = CurrentRid();
        string fileName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "onnxruntime.dll"
            : RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "libonnxruntime.dylib"
            : "libonnxruntime.so";

        var candidates = new List<string> { Path.Combine(AppContext.BaseDirectory, fileName) };
        if (rid is not null)
            candidates.Insert(0, Path.Combine(AppContext.BaseDirectory, "runtimes", rid, "native", fileName));

        foreach (var path in candidates)
        {
            if (!File.Exists(path)) continue;
            if (NativeLibrary.TryLoad(path, out IntPtr handle)) return handle;

            // Có file đi kèm mà không nạp được: báo lỗi rõ ràng, KHÔNG để .NET rơi về bản
            // của hệ điều hành (bản đó lệch phiên bản và làm app crash không báo lỗi).
            throw new DllNotFoundException(
                $"Không nạp được {path} (DLL không khởi động được). " +
                "Thường do Microsoft Visual C++ Redistributable trên máy quá cũ.");
        }

        // Trên Windows bắt buộc dùng bản đi kèm: nếu để .NET tự tìm, nó sẽ lấy bản cũ trong System32.
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new DllNotFoundException(
                $"Thiếu onnxruntime.dll đi kèm app (đã tìm: {string.Join("; ", candidates)}). Hãy build lại app.");

        return IntPtr.Zero; // Nền tảng khác (ví dụ Android): để .NET tự tìm như bình thường.
    }

    private static string? CurrentRid()
    {
        string? os = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "win"
            : RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? "linux"
            : RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "osx"
            : null;
        string? arch = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "x86",
            _ => null,
        };
        return os is null || arch is null ? null : $"{os}-{arch}";
    }
}
