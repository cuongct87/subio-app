using System.Security.Cryptography;

namespace Subio.Core.Download;

/// <param name="ExpectedBytes">Kích thước đúng của file.</param>
/// <param name="Sha256">Mã SHA-256 đúng của file (chữ hoa hoặc thường đều được).</param>
public sealed record ModelInfo(string DisplayName, string FileName, Uri Url, long ExpectedBytes, string Sha256);

public static class ModelCatalog
{
    /// <summary>
    /// Silero VAD v5.1.2 (MIT), ghim theo tag v5.1.2 trên GitHub snakers4/silero-vad.
    /// SHA-256: Kiro tính từ file tải tại đúng URL dưới đây ngày 20/11/2026
    /// (GitHub không công bố SHA-256 cho file này).
    /// </summary>
    public static readonly ModelInfo SileroVad = new(
        "Silero VAD",
        "silero_vad_v5.1.2.onnx",
        new Uri("https://raw.githubusercontent.com/snakers4/silero-vad/v5.1.2/src/silero_vad/data/silero_vad.onnx"),
        2_327_524,
        "2623a2953f6ff3d2c1e61740c6cdb7168133479b267dfef114a4a3cc5bdd788f");

    /// <summary>
    /// Whisper base đa ngôn ngữ, định dạng ggml của whisper.cpp (MIT).
    /// SHA-256 lấy từ con trỏ Git LFS do Hugging Face công bố:
    /// https://huggingface.co/ggerganov/whisper.cpp/raw/main/ggml-base.bin (oid sha256),
    /// Kiro đã đối chiếu với file tải về ngày 20/11/2026: khớp.
    /// </summary>
    public static readonly ModelInfo WhisperBase = new(
        "Whisper base",
        "ggml-base.bin",
        new Uri("https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin"),
        147_951_465,
        "60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe");

    /// <summary>
    /// Whisper small đa ngôn ngữ (MIT). SHA-256 lấy từ con trỏ Git LFS Hugging Face công bố:
    /// https://huggingface.co/ggerganov/whisper.cpp/raw/main/ggml-small.bin (đọc ngày 20/11/2026).
    /// </summary>
    public static readonly ModelInfo WhisperSmall = new(
        "Whisper small",
        "ggml-small.bin",
        new Uri("https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small.bin"),
        487_601_967,
        "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b");

    /// <summary>
    /// Whisper large-v3-turbo bản đầy đủ (MIT). Mốc 2 chỉ dùng để tạo đáp án chấm CER (founder chọn, 20/11/2026).
    /// SHA-256 lấy từ con trỏ Git LFS Hugging Face công bố:
    /// https://huggingface.co/ggerganov/whisper.cpp/raw/main/ggml-large-v3-turbo.bin (đọc ngày 20/11/2026).
    /// </summary>
    public static readonly ModelInfo WhisperLargeV3Turbo = new(
        "Whisper large-v3-turbo",
        "ggml-large-v3-turbo.bin",
        new Uri("https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo.bin"),
        1_624_555_275,
        "1fc70f774d38eb169993ac391eea357ef47c88757ef72ee5943879b7e8e2bc69");

    /// <summary>
    /// Whisper large-v3-turbo, bản nén q5_0 (MIT). Mốc 2 dùng cho phép thử D (founder chọn, 20/11/2026).
    /// SHA-256 lấy từ con trỏ Git LFS Hugging Face công bố:
    /// https://huggingface.co/ggerganov/whisper.cpp/raw/main/ggml-large-v3-turbo-q5_0.bin (đọc ngày 20/11/2026).
    /// </summary>
    public static readonly ModelInfo WhisperLargeV3TurboQ5 = new(
        "Whisper large-v3-turbo (q5_0)",
        "ggml-large-v3-turbo-q5_0.bin",
        new Uri("https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q5_0.bin"),
        574_041_195,
        "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2");

    /// <summary>
    /// Whisper large-v3-turbo, bản nén q8_0 (MIT). Mốc 2: thử theo ý Gemini (q8_0 có thể nhanh hơn q5_0 trên một số máy).
    /// SHA-256 lấy từ con trỏ Git LFS Hugging Face công bố:
    /// https://huggingface.co/ggerganov/whisper.cpp/raw/main/ggml-large-v3-turbo-q8_0.bin (đọc ngày 20/11/2026).
    /// </summary>
    public static readonly ModelInfo WhisperLargeV3TurboQ8 = new(
        "Whisper large-v3-turbo (q8_0)",
        "ggml-large-v3-turbo-q8_0.bin",
        new Uri("https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q8_0.bin"),
        874_188_075,
        "317eb69c11673c9de1e1f0d459b253999804ec71ac4c23c17ecf5fbe24e259a1");

    public static ModelInfo WhisperByName(string name) => name switch
    {
        "base" => WhisperBase,
        "small" => WhisperSmall,
        "turbo" or "large-v3-turbo-q5_0" => WhisperLargeV3TurboQ5,
        "turbo8" or "large-v3-turbo-q8_0" => WhisperLargeV3TurboQ8,
        "turbo-full" or "large-v3-turbo" => WhisperLargeV3Turbo,
        _ => throw new ArgumentException($"Không có model \"{name}\". Chọn: base, small, turbo, turbo8, turbo-full.", nameof(name)),
    };
}

/// <summary>
/// Tải model lần đầu vào thư mục của app; lần sau dùng lại file đã có.
/// File nào sai kích thước hoặc sai SHA-256 đều bị xóa và báo lỗi.
/// </summary>
public sealed class ModelDownloader
{
    private readonly HttpClient _http;
    private readonly string _directory;

    public ModelDownloader(HttpClient http, string directory)
    {
        _http = http;
        _directory = directory;
    }

    public string GetPath(ModelInfo model) => Path.Combine(_directory, model.FileName);

    /// <param name="progress">Nhận tỉ lệ 0..1.</param>
    public async Task<string> EnsureAsync(ModelInfo model, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        string path = GetPath(model);
        if (File.Exists(path))
        {
            if (await IsValidAsync(path, model, cancellationToken))
            {
                progress?.Report(1);
                return path;
            }
            // File cũ hỏng hoặc bị sửa: xóa rồi tải lại.
            File.Delete(path);
        }

        Directory.CreateDirectory(_directory);
        string partPath = path + ".part";

        using (var response = await _http.GetAsync(model.Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            long total = response.Content.Headers.ContentLength ?? model.ExpectedBytes;

            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var target = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);

            var buffer = new byte[1 << 16];
            long written = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                written += read;
                progress?.Report(total > 0 ? Math.Min(1.0, (double)written / total) : 0);
            }
        }

        long actual = new FileInfo(partPath).Length;
        if (actual != model.ExpectedBytes)
        {
            File.Delete(partPath);
            throw new InvalidDataException(
                $"Tải {model.DisplayName} không trọn vẹn: nhận {actual:N0} byte, cần {model.ExpectedBytes:N0} byte.");
        }

        string hash = await ComputeSha256Async(partPath, cancellationToken);
        if (!string.Equals(hash, model.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(partPath);
            throw new InvalidDataException(
                $"File {model.DisplayName} tải về sai mã SHA-256 (nhận {hash}, cần {model.Sha256}). Đã xóa file.");
        }

        File.Move(partPath, path, overwrite: true);
        progress?.Report(1);
        return path;
    }

    public static async Task<bool> IsValidAsync(string path, ModelInfo model, CancellationToken cancellationToken)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length != model.ExpectedBytes) return false;
        string hash = await ComputeSha256Async(path, cancellationToken);
        return string.Equals(hash, model.Sha256, StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, useAsync: true);
        byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
