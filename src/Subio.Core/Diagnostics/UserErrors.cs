using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Subio.Core.Diagnostics;

/// <summary>
/// Bản hoàn chỉnh (A3): lời báo lỗi cho khách luôn bằng tiếng Việt dễ hiểu.
/// Chi tiết kỹ thuật (tiếng Anh của Windows / .NET) chỉ ghi vào log bằng <see cref="ErrorLog"/>.
/// </summary>
public static class UserErrors
{
    public const string AnotherSubio = "Có một Subio khác đang chạy. Tắt bớt rồi thử lại.";
    public const string Unexpected = "Có lỗi không mong đợi. Chi tiết đã ghi vào log (Nâng cao → Mở thư mục log).";

    /// <summary>File đang bị tiến trình khác mở (Windows: ERROR_SHARING_VIOLATION 32 / ERROR_LOCK_VIOLATION 33).</summary>
    public static bool IsFileInUse(Exception ex) =>
        ex is IOException and not FileNotFoundException and not DirectoryNotFoundException && (ex.HResult & 0xFFFF) is 32 or 33;

    public static string Explain(Exception ex) => ex switch
    {
        AggregateException { InnerException: { } inner } => Explain(inner),
        _ when IsFileInUse(ex) => AnotherSubio,
        UnauthorizedAccessException => "Windows không cho Subio ghi vào thư mục của mình. Tắt Subio rồi mở lại.",
        HttpRequestException => "Không kết nối được mạng. Kiểm tra Internet rồi thử lại.",
        TaskCanceledException or TimeoutException => "Mạng chậm quá, chưa xong. Thử lại sau ít phút.",
        InvalidDataException => "File model tải về bị hỏng. Lần bấm Bắt đầu sau Subio sẽ tải lại.",
        OutOfMemoryException or InsufficientMemoryException => "Máy không đủ bộ nhớ. Tắt bớt app khác rồi thử lại.",
        DllNotFoundException or BadImageFormatException or EntryPointNotFoundException =>
            "Thiếu thành phần của Windows. Chạy file vc_redist.x64.exe trong thư mục Subio rồi mở lại Subio.",
        ExternalException => "Không bắt được tiếng của app này. Phát lại video rồi thử lại.",
        IOException => "Không đọc / ghi được file của Subio. Tắt Subio rồi mở lại.",
        _ => Unexpected,
    };
}

/// <summary>Ghi chi tiết lỗi vào %LOCALAPPDATA%\Subio\logs\loi-YYYYMMDD.log. Không bao giờ ném lỗi.</summary>
public static class ErrorLog
{
    public static string FileFor(string directory, DateTime now) =>
        Path.Combine(directory, $"loi-{now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");

    public static void Write(string where, Exception ex, string? directory = null)
    {
        try
        {
            directory ??= AppPaths.Logs;
            Directory.CreateDirectory(directory);
            var now = DateTime.Now;
            string text = $"{now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} [{where}] (PID {Environment.ProcessId}) {ex}{Environment.NewLine}";
            // Mở chung (FileShare.ReadWrite) để hai Subio cùng ghi được, không làm hỏng việc gì.
            using var fs = new FileStream(FileFor(directory, now), FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new UTF8Encoding(false).GetBytes(text);
            fs.Write(bytes, 0, bytes.Length);
        }
        catch (Exception)
        {
            // Ghi log lỗi mà cũng lỗi thì bỏ qua.
        }
    }

    /// <summary>
    /// Ghi một dòng chẩn đoán thường (không phải exception) vào cùng file loi-*.log.
    /// Founder 30/11 giai đoạn 1: lỗi fullscreen cần DỮ LIỆU THẬT lúc chạy (rect, DPI, z-order)
    /// thay vì đoán — caller tự giới hạn tần suất.
    /// </summary>
    public static void WriteInfo(string where, string message, string? directory = null)
    {
        try
        {
            directory ??= AppPaths.Logs;
            Directory.CreateDirectory(directory);
            var now = DateTime.Now;
            string text = $"{now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} [{where}] (PID {Environment.ProcessId}) {message}{Environment.NewLine}";
            using var fs = new FileStream(FileFor(directory, now), FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new UTF8Encoding(false).GetBytes(text);
            fs.Write(bytes, 0, bytes.Length);
        }
        catch (Exception)
        {
        }
    }
}
