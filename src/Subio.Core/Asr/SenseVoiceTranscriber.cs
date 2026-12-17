using SherpaOnnx;
using Subio.Core.Download;

namespace Subio.Core.Asr;

/// <summary>
/// File model SenseVoice-Small (int8, định dạng sherpa-onnx) do Subio tự chuyển từ trọng số chính thức của Alibaba
/// trên GitHub Actions (quy trình .github/workflows/sensevoice-onnx.yml chạy trên main, run 44729161849, 20/11/2026;
/// trọng số Hugging Face FunAudioLLM/SenseVoiceSmall snapshot 3847d57b). App tải từ GitHub Release công khai
/// cuongct87/subio-models (xem <see cref="ModelSources"/>), không phụ thuộc artifact 90 ngày.
/// Giấy phép model: FunASR Model License 1.1 (xem giay-phep/). Ghi nguồn bắt buộc: <see cref="Attribution"/>.
/// SHA-256 lấy từ SHA256SUMS.txt của artifact, Kiro đã đối chiếu với file tải về: khớp.
/// </summary>
public static class SenseVoiceModel
{
    public const string Attribution = "Nhận dạng giọng nói: SenseVoice-Small – Alibaba FunAudioLLM (FunASR Model License 1.1)";

    /// <summary>Nơi app lưu model trên máy.</summary>
    public static string Directory => Path.Combine(AppPaths.Models, "sensevoice-small");

    public static readonly ModelInfo Model = new(
        "SenseVoice-Small", "model.int8.onnx", ModelSources.SenseVoiceFile("model.int8.onnx"),
        239_233_841, "c71f0ce00bec95b07744e116345e33d8cbbe08cef896382cf907bf4b51a2cd51");

    public static readonly ModelInfo Tokens = new(
        "SenseVoice-Small (tokens)", "tokens.txt", ModelSources.SenseVoiceFile("tokens.txt"),
        315_894, "f449eb28dc567533d7fa59be34e2abca8784f771850c78a47fb731a31429a1dc");

    /// <summary>
    /// Có sẵn và đúng SHA-256 thì dùng; thiếu thì tải từ GitHub Release công khai (<see cref="ModelSources"/>).
    /// File tải về sai kích thước / sai SHA-256 bị xóa và báo lỗi (xem <see cref="ModelDownloader"/>).
    /// </summary>
    /// <param name="progress">Tỉ lệ 0..1 của cả hai file (theo dung lượng).</param>
    /// <param name="directory">Thư mục lưu; mặc định <see cref="Directory"/> (công cụ đo dùng thư mục tạm để thử tải thật).</param>
    public static async Task<(string Model, string Tokens)> EnsureAsync(HttpClient http, IProgress<double>? progress, CancellationToken cancellationToken,
        string? directory = null)
    {
        var downloader = new ModelDownloader(http, directory ?? Directory);
        double total = Model.ExpectedBytes + Tokens.ExpectedBytes;
        var tokensProgress = progress is null ? null : new Progress<double>(p => progress.Report(p * Tokens.ExpectedBytes / total));
        string tokens = await downloader.EnsureAsync(Tokens, tokensProgress, cancellationToken);
        var modelProgress = progress is null ? null : new Progress<double>(p => progress.Report((Tokens.ExpectedBytes + p * Model.ExpectedBytes) / total));
        string model = await downloader.EnsureAsync(Model, modelProgress, cancellationToken);
        return (model, tokens);
    }

    /// <summary>Đường dẫn model và tokens nếu cả hai có mặt và đúng SHA-256; không thì null.</summary>
    public static async Task<(string Model, string Tokens)?> FindAsync(CancellationToken cancellationToken)
    {
        string model = Path.Combine(Directory, Model.FileName);
        string tokens = Path.Combine(Directory, Tokens.FileName);
        if (!await ModelDownloader.IsValidAsync(model, Model, cancellationToken)) return null;
        if (!await ModelDownloader.IsValidAsync(tokens, Tokens, cancellationToken)) return null;
        return (model, tokens);
    }
}

/// <summary>
/// SenseVoice-Small chạy CPU qua sherpa-onnx (Apache-2.0). Việc 05 đo trên bộ thử (CPU, chọn sẵn ngôn ngữ):
/// CER Anh 1,2%, Nhật 13,5%, Hàn 20,7%, Trung 7,1%; trễ câu 0,6–1,9 s. Không an toàn đa luồng: gọi tuần tự.
/// </summary>
public sealed class SenseVoiceTranscriber : ITranscriber, IDisposable
{
    /// <summary>Ngôn ngữ SenseVoice nhận (mã của <see cref="VideoLanguage"/>).</summary>
    public static readonly IReadOnlySet<string> SupportedLanguages = new HashSet<string> { VideoLanguage.Auto, "zh", "en", "ja", "ko" };

    private readonly OfflineRecognizer _recognizer;
    private readonly Func<string, string>? _postProcess;
    private readonly string _language;

    /// <param name="postProcess">Đổi chữ sau khi nghe, ví dụ <see cref="ChineseConverter.ToTraditional"/> cho tiếng Trung phồn thể.</param>
    public SenseVoiceTranscriber(string modelPath, string tokensPath, string language, Func<string, string>? postProcess = null)
    {
        _postProcess = postProcess;
        _language = language;
        if (!SupportedLanguages.Contains(language))
            throw new ArgumentException($"SenseVoice không hỗ trợ ngôn ngữ \"{language}\".", nameof(language));

        var config = new OfflineRecognizerConfig();
        config.FeatConfig.SampleRate = 16000;
        config.FeatConfig.FeatureDim = 80;
        config.ModelConfig.Tokens = tokensPath;
        config.ModelConfig.SenseVoice.Model = modelPath;
        config.ModelConfig.SenseVoice.Language = language; // "auto" hoặc zh / en / ja / ko
        config.ModelConfig.SenseVoice.UseInverseTextNormalization = 1; // có dấu câu, số viết bằng chữ số
        config.ModelConfig.NumThreads = Math.Clamp(Environment.ProcessorCount / 4, 2, 4);
        config.ModelConfig.Provider = "cpu";
        config.ModelConfig.Debug = 0;
        config.DecodingMethod = "greedy_search";
        _recognizer = new OfflineRecognizer(config);
    }

    public Task<TranscriptionResult> TranscribeAsync(float[] samples16kMono, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = _recognizer.CreateStream();
        stream.AcceptWaveform(16000, samples16kMono);
        _recognizer.Decode(stream);
        // Việc 16 (lỗi 2): nếu người dùng đã chọn sẵn ngôn ngữ nguồn (ja/zh/ko/en), trả luôn mã ngôn ngữ đó cho cổng kiểm tra và log.
        string text = stream.Result.Text.Trim();
        if (_postProcess is not null && text.Length > 0) text = _postProcess(text);
        return Task.FromResult(new TranscriptionResult(text, _language == VideoLanguage.Auto ? null : _language));
    }

    public void Dispose() => _recognizer.Dispose();
}
