namespace Subio.Core.Vad;

public interface IVoiceActivityDetector
{
    /// <summary>Số mẫu mỗi khung (Silero ở 16 kHz: 512 mẫu = 32 ms).</summary>
    int FrameSize { get; }

    /// <summary>Xác suất khung có tiếng nói, từ 0 đến 1.</summary>
    float Predict(ReadOnlySpan<float> frame);

    void Reset();
}
