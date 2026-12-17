using System.Text;
using Whisper.net;

namespace Subio.Core.Asr;

public sealed record TranscriptionResult(string Text, string? Language);

public interface ITranscriber
{
    /// <summary>Chuyển âm thanh 16 kHz mono thành chữ.</summary>
    Task<TranscriptionResult> TranscribeAsync(float[] samples16kMono, CancellationToken cancellationToken);
}

/// <summary>
/// Tùy chọn giải mã của Whisper. Mặc định (tất cả null / false / 0) = giữ nguyên mặc định của Whisper.net như Mốc 1.
/// </summary>
public sealed record WhisperDecodeOptions
{
    /// <summary>Không dùng chữ của đoạn trước làm ngữ cảnh (chống lặp chữ).</summary>
    public bool NoContext { get; init; }

    /// <summary>Nhiệt độ ban đầu. null = mặc định Whisper.net (0,2). Cơ chế tăng nhiệt khi lặp vẫn giữ nguyên.</summary>
    public float? Temperature { get; init; }

    /// <summary>Số nhánh beam search. 0 hoặc 1 = greedy (mặc định).</summary>
    public int BeamSize { get; init; }

    /// <summary>Câu mồi đặt trước mỗi đoạn (ví dụ để ép kiểu chữ giản thể / phồn thể).</summary>
    public string? Prompt { get; init; }

    public static WhisperDecodeOptions Default { get; } = new();
}

/// <summary>Whisper.net chạy trên máy. Không an toàn đa luồng: gọi tuần tự.</summary>
public sealed class WhisperTranscriber : ITranscriber, IDisposable
{
    private readonly WhisperFactory _factory;
    private readonly WhisperProcessor _processor;

    public WhisperTranscriber(string modelPath, string language = "auto", WhisperDecodeOptions? options = null)
    {
        options ??= WhisperDecodeOptions.Default;
        _factory = WhisperFactory.FromPath(modelPath);
        var builder = _factory.CreateBuilder()
            .WithLanguage(language)
            .WithThreads(Math.Max(1, Environment.ProcessorCount / 2));

        if (options.NoContext) builder = builder.WithNoContext();
        if (options.Temperature is { } t) builder = builder.WithTemperature(t);
        if (options.BeamSize > 1) builder = builder.WithBeamSearchSamplingStrategy(b => b.WithBeamSize(options.BeamSize));
        if (!string.IsNullOrEmpty(options.Prompt)) builder = builder.WithPrompt(options.Prompt);

        _processor = builder.Build();
    }

    public async Task<TranscriptionResult> TranscribeAsync(float[] samples16kMono, CancellationToken cancellationToken)
    {
        var text = new StringBuilder();
        string? language = null;
        await foreach (var segment in _processor.ProcessAsync(samples16kMono, cancellationToken))
        {
            text.Append(segment.Text);
            if (string.IsNullOrEmpty(language) && !string.IsNullOrEmpty(segment.Language))
                language = segment.Language;
        }
        return new TranscriptionResult(text.ToString().Trim(), language);
    }

    public void Dispose()
    {
        _processor.Dispose();
        _factory.Dispose();
    }
}
