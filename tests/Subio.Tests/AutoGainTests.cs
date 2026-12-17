using Subio.Core.Audio;
using Subio.Core.Vad;

namespace Subio.Tests;

/// <summary>
/// 29/11 — lời nói nhỏ: cân bằng âm lượng tự động (InputLevelNormalizer trong SpeechSegmenter)
/// + ngưỡng VAD thích ứng. FakeVad trả xác suất theo số khung, độc lập với biên độ mẫu,
/// nên đo được đúng "audio được khuếch đại bao nhiêu" và "ngưỡng có hạ không".
/// </summary>
public class AutoGainTests
{
    /// <summary>VAD giả: xác suất lấy từ hàm theo số thứ tự khung gọi Predict.</summary>
    private sealed class ScriptedVad : IVoiceActivityDetector
    {
        private readonly Func<int, float> _prob;
        public int Calls;
        public ScriptedVad(Func<int, float> prob) => _prob = prob;
        public int FrameSize => 512;
        public float Predict(ReadOnlySpan<float> frame) => _prob(Calls++);
        public void Reset() => Calls = 0;
    }

    private const int F = 512;

    private static float[] Frames(int count, float value) => Enumerable.Repeat(value, count * F).ToArray();
    private static float[] Concat(params float[][] parts) => parts.SelectMany(p => p).ToArray();

    private static double Rms(float[] samples)
    {
        double sum = 0;
        foreach (var s in samples) sum += (double)s * s;
        return Math.Sqrt(sum / samples.Length);
    }

    // Xác suất: `silence` khung đầu im, `speech` khung nói, `tail` khung im cuối.
    private static ScriptedVad Prob(int silence, int speech, int tail, float speechProb)
    {
        int i = 0;
        return new ScriptedVad(_ =>
        {
            i++;
            if (i <= silence) return 0f;
            if (i <= silence + speech) return speechProb;
            return 0f;
        });
    }

    [Fact]
    public void QuietSpeech_IsBoosted_BeforeAsr()
    {
        // Lời nói nhỏ: mẫu 0,02 (RMS ~ -34 dB), VAD vẫn thấy (0,9).
        var segmenter = new SpeechSegmenter(Prob(10, 60, 20, 0.9f));
        var audio = Concat(Frames(10, 0f), Frames(60, 0.02f), Frames(20, 0f));

        var segment = Assert.Single(segmenter.Push(audio));

        // Mục tiêu ~0,08 RMS sau khuếch đại; đoạn gồm cả đệm im nên RMS tổng thấp hơn một chút.
        Assert.True(Rms(segment.Samples) > 0.05,
            $"RMS sau cân bằng = {Rms(segment.Samples):F3}, kỳ vọng > 0,05 (đầu vào chỉ 0,02).");
    }

    [Fact]
    public void QuietSpeech_WithoutAutoGain_StaysQuiet()
    {
        var opts = new SpeechSegmenterOptions { AutoGain = false, AdaptiveThresholds = false };
        var segmenter = new SpeechSegmenter(Prob(10, 60, 20, 0.9f), opts);
        var audio = Concat(Frames(10, 0f), Frames(60, 0.02f), Frames(20, 0f));

        var segment = Assert.Single(segmenter.Push(audio));

        Assert.True(Rms(segment.Samples) < 0.03,
            $"RMS = {Rms(segment.Samples):F3} — tắt AutoGain thì audio phải gần nguyên bản.");
    }

    [Fact]
    public void LoudSpeech_IsNotAttenuatedOrBoosted()
    {
        // Mức vào đã to (0,3): độ lợi phải giữ 1 — không giảm, không tăng.
        var segmenter = new SpeechSegmenter(Prob(5, 30, 20, 0.9f));
        var audio = Concat(Frames(5, 0f), Frames(30, 0.3f), Frames(20, 0f));

        var segment = Assert.Single(segmenter.Push(audio));

        // 0,3 × sqrt(30/42 khung nói trong đoạn) ≈ 0,25 — nếu bị khuếch đại sẽ cao hơn rõ.
        Assert.True(Rms(segment.Samples) < 0.28,
            $"RMS = {Rms(segment.Samples):F3} — audio to không được đẩy lên thêm.");
    }

    [Fact]
    public void MusicLikeSignal_IsNotBoosted()
    {
        // Nhạc nền: VAD chỉ nghi 0,1 (< ProbMin 0,15) → độ lợi không tăng dù mức vừa phải.
        var segmenter = new SpeechSegmenter(new ScriptedVad(_ => 0.1f));
        var audio = Frames(200, 0.05f);

        Assert.Empty(segmenter.Push(audio));
        Assert.Null(segmenter.Flush());
    }

    [Fact]
    public void DigitalSilence_IsNeverAmplified()
    {
        // Nhiễu số cực nhỏ (RMS 0,0002 < MinInputRms): dù VAD "nghe nhầm" 0,9 cũng không được tăng.
        // Đoạn vẫn hình thành (VAD quyết định), nhưng mẫu gửi ASR phải gần nguyên bản.
        var segmenter = new SpeechSegmenter(new ScriptedVad(_ => 0.9f));
        var audio = Frames(200, 0.0002f);

        Assert.Empty(segmenter.Push(audio)); // nói liền, chưa chốt
        var segment = segmenter.Flush();
        Assert.NotNull(segment);
        Assert.True(Rms(segment!.Samples) < 0.001,
            $"RMS = {Rms(segment.Samples):F4} — nhiễu số không được khuếch đại.");
    }

    [Fact]
    public void Normalizer_Gain_RespectsMax_AndReleases()
    {
        var n = new InputLevelNormalizer();

        // Tiếng nói cực nhỏ nhưng VAD thấy → tăng tới trần maxGain (12×, founder 30/11), không vượt.
        for (int i = 0; i < 50; i++) n.Observe(0.001f, 0.9f);
        Assert.True(n.Gain > 10f && n.Gain <= 12.0001f, $"Gain = {n.Gain:F3}, kỳ vọng sát trần 12.");

        // Nhạc / im lặng (VAD thấp) → độ lợi nhả dần về 1, không đứng ở mức cao.
        for (int i = 0; i < 200; i++) n.Observe(0.05f, 0.05f);
        Assert.True(n.Gain < 1.5f, $"Gain sau nhạc nền = {n.Gain:F3}, kỳ vọng về gần 1.");
    }

    [Fact]
    public void AdaptiveThresholds_LetBorderlineSpeech_InQuietScenes()
    {
        // VAD chỉ cho 0,4 — dưới StartThreshold 0,5 nhưng trên EndThreshold 0,35.
        // Cảnh yên tĩnh (mức vào 0,01) → ngưỡng thích ứng hạ còn ~0,375 → bắt được.
        var quiet = new SpeechSegmenterOptions { AutoGain = false, AdaptiveThresholds = true };
        var segmenter = new SpeechSegmenter(Prob(0, 150, 20, 0.4f), quiet);
        var audio = Concat(Frames(150, 0.01f), Frames(20, 0f));

        Assert.Single(segmenter.Push(audio));

        // Tắt thích ứng → 0,4 không bao giờ chạm ngưỡng 0,5 → không có đoạn nào.
        var fixedOpts = new SpeechSegmenterOptions { AutoGain = false, AdaptiveThresholds = false };
        var segmenter2 = new SpeechSegmenter(Prob(0, 150, 20, 0.4f), fixedOpts);
        Assert.Empty(segmenter2.Push(audio));
    }

    [Fact]
    public void AdaptiveThresholds_StayNormal_InLoudScenes()
    {
        // Cảnh to (mức vào 0,3) → ngưỡng giữ nguyên → 0,4 vẫn không đủ bắt đầu đoạn.
        var opts = new SpeechSegmenterOptions { AutoGain = false, AdaptiveThresholds = true };
        var segmenter = new SpeechSegmenter(Prob(0, 150, 20, 0.4f), opts);
        var audio = Concat(Frames(150, 0.3f), Frames(20, 0f));

        Assert.Empty(segmenter.Push(audio));
    }
}
