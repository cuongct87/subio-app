using System.Diagnostics;
using Whisper.net.LibraryLoader;

namespace Subio.Core.Asr;

/// <summary>
/// Chọn bộ chạy Whisper: card đồ họa (Vulkan) trước, không có hoặc lỗi thì tự quay về CPU.
/// Mốc 2 đo trên Intel Iris Xe: Vulkan làm trễ câu giảm ~2,5–3 s → ~1–1,3 s, CPU 50% → 2–3%.
/// Phải gọi <see cref="Configure"/> trước khi tạo WhisperTranscriber đầu tiên.
/// Gói Whisper.net.Runtime.Vulkan phải có trong app (Subio.App tham chiếu).
/// </summary>
public static class WhisperRuntime
{
    public static void Configure(bool preferGpu)
    {
        RuntimeOptions.RuntimeLibraryOrder = preferGpu
            ? [RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu]
            : [RuntimeLibrary.Cpu];
    }

    /// <summary>
    /// Whisper đang chạy bằng card đồ họa không. Đọc danh sách thư viện đã nạp của tiến trình
    /// (bản Vulkan nằm trong thư mục runtimes/vulkan/). Chỉ đúng sau khi đã tạo WhisperTranscriber.
    /// </summary>
    public static bool IsGpuLoaded()
    {
        foreach (ProcessModule m in Process.GetCurrentProcess().Modules)
        {
            string path = m.FileName.Replace('/', '\\').ToLowerInvariant();
            if (path.Contains(@"\vulkan\") && path.Contains("whisper")) return true;
            if (path.Contains("ggml-vulkan")) return true;
        }
        return false;
    }
}
