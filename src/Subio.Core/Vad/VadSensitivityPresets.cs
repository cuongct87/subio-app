namespace Subio.Core.Vad;

/// <summary>
/// Việc 16 (lỗi 4): các mức độ nhạy nghe (ngưỡng VAD) chọn được trong Nâng cao.
/// Mặc định ("default") GIỮ NGUYÊN 100% thông số bản 30/11 (Start 0,25 / End 0,175).
/// </summary>
public sealed record VadSensitivityPreset(
    string Id,
    string DisplayName,
    float StartThreshold,
    float EndThreshold,
    int MinSilenceMs,
    int MinSpeechMs,
    int PadMs)
{
    public SpeechSegmenterOptions ToSegmenterOptions() => new()
    {
        StartThreshold = StartThreshold,
        EndThreshold = EndThreshold,
        MinSilenceMs = MinSilenceMs,
        MinSpeechMs = MinSpeechMs,
        PadMs = PadMs,
        MaxSpeechMs = 6000,
        CutAtSoftestPause = true,
    };
}

public static class VadSensitivityPresets
{
    public const string DefaultId = "default";
    public const string HighId = "high";
    public const string VeryHighId = "very-high";
    public const string LowId = "low";

    public static IReadOnlyList<VadSensitivityPreset> All { get; } =
    [
        new(DefaultId,  "Mặc định như 30/11 (0,25)",          0.25f, 0.175f, 200, 100, 250),
        new(HighId,     "Nhạy: giọng nhỏ / thì thầm (0,15)",  0.15f, 0.105f, 300,  80, 300),
        new(VeryHighId, "Rất nhạy: thều thào / 2–3 người (0,10)", 0.10f, 0.070f, 350, 70, 350),
        new(LowId,      "Ít nhạy: lọc nhạc nền (0,40)",       0.40f, 0.280f, 250, 150, 200),
    ];

    public static VadSensitivityPreset Find(string? id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
