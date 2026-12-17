using System.Security.Cryptography;
using System.Text;
using SherpaOnnx;
using Subio.Core;
using Subio.Core.Asr;
using Subio.Core.Download;

/// <summary>
/// Mốc 2, phép thử G: SenseVoice-Small (bản int8 của sherpa-onnx) chạy trên CPU. CHỈ ĐỂ ĐO, không đưa vào app.
///
/// Giấy phép: mã sherpa-onnx Apache 2.0; file model theo "FunASR Model Open Source License 1.1" (Alibaba),
/// cho dùng / sao chép / sửa / chia sẻ, có ghi "for reference and learning purposes only" – chưa rõ có cho
/// app thương mại không. Dùng ở đây là đánh giá trên máy founder.
/// </summary>
internal sealed class SenseVoiceTranscriber : ITranscriber, IDisposable
{
    // Ghim theo commit 2365baea của kho Hugging Face csukuangfj/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-2024-07-17.
    private const string Revision = "2365baeacb507f821a0c8120fcee3d484dba7a07";
    private const string BaseUrl = "https://huggingface.co/csukuangfj/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-2024-07-17/resolve/" + Revision + "/";

    /// <summary>SHA-256 theo con trỏ Git LFS Hugging Face công bố (đọc ngày 20/11/2026).</summary>
    private static readonly ModelInfo Model = new(
        "SenseVoice-Small int8", "sensevoice-small-int8.onnx", new Uri(BaseUrl + "model.int8.onnx"),
        239_233_841, "c71f0ce00bec95b07744e116345e33d8cbbe08cef896382cf907bf4b51a2cd51");

    /// <summary>tokens.txt không qua Git LFS nên Hugging Face chỉ công bố mã git blob SHA-1; Kiro kiểm theo mã đó.</summary>
    private const long TokensBytes = 315_894;
    private const string TokensGitBlobSha1 = "2cfc92fc2ff26aaa690b7c01fd96b41109413881";

    private static string? _modelPath;
    private static string? _tokensPath;

    private readonly OfflineRecognizer _recognizer;

    public SenseVoiceTranscriber(string language)
    {
        if (_modelPath is null || _tokensPath is null) throw new InvalidOperationException("Gọi EnsureModelAsync trước.");
        var config = new OfflineRecognizerConfig();
        config.FeatConfig.SampleRate = 16000;
        config.FeatConfig.FeatureDim = 80;
        config.ModelConfig.Tokens = _tokensPath;
        config.ModelConfig.SenseVoice.Model = _modelPath;
        config.ModelConfig.SenseVoice.Language = language; // "auto" hoặc zh / en / ja / ko
        config.ModelConfig.SenseVoice.UseInverseTextNormalization = 1; // có dấu câu, số viết bằng chữ số
        config.ModelConfig.NumThreads = 4;
        config.ModelConfig.Provider = "cpu";
        config.ModelConfig.Debug = 0;
        config.DecodingMethod = "greedy_search";
        _recognizer = new OfflineRecognizer(config);
    }

    /// <returns>Dung lượng model (byte).</returns>
    public static async Task<long> EnsureModelAsync()
    {
        string dir = Path.Combine(AppPaths.Models, "sensevoice");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        _modelPath = await new ModelDownloader(http, dir).EnsureAsync(Model, null, default);

        string tokens = Path.Combine(dir, "tokens.txt");
        if (!File.Exists(tokens) || !TokensValid(File.ReadAllBytes(tokens)))
        {
            var bytes = await http.GetByteArrayAsync(BaseUrl + "tokens.txt");
            if (!TokensValid(bytes)) throw new InvalidDataException("tokens.txt tải về sai kích thước hoặc sai mã git blob SHA-1.");
            await File.WriteAllBytesAsync(tokens, bytes);
        }
        _tokensPath = tokens;
        return Model.ExpectedBytes;
    }

    private static bool TokensValid(byte[] bytes)
    {
        if (bytes.Length != TokensBytes) return false;
        var header = Encoding.ASCII.GetBytes($"blob {bytes.Length}\0");
        var sha1 = SHA1.HashData(header.Concat(bytes).ToArray());
        return Convert.ToHexString(sha1).Equals(TokensGitBlobSha1, StringComparison.OrdinalIgnoreCase);
    }

    public Task<TranscriptionResult> TranscribeAsync(float[] samples16kMono, CancellationToken cancellationToken)
    {
        using var stream = _recognizer.CreateStream();
        stream.AcceptWaveform(16000, samples16kMono);
        _recognizer.Decode(stream);
        return Task.FromResult(new TranscriptionResult(stream.Result.Text.Trim(), null));
    }

    public void Dispose() => _recognizer.Dispose();
}
