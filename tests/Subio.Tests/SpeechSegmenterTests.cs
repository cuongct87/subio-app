using Subio.Core.Vad;

namespace Subio.Tests;

public class SpeechSegmenterTests
{
    /// <summary>VAD giả: lấy giá trị mẫu đầu tiên của khung làm xác suất.</summary>
    private sealed class FakeVad : IVoiceActivityDetector
    {
        public int FrameSize => 512;
        public float Predict(ReadOnlySpan<float> frame) => frame[0];
        public void Reset() { }
    }

    private const float Speech = 0.9f;
    private const float Silence = 0.0f;

    private static float[] Frames(int count, float value) => Enumerable.Repeat(value, count * 512).ToArray();

    private static float[] Concat(params float[][] parts) => parts.SelectMany(p => p).ToArray();

    [Fact]
    public void SpeechThenSilence_EmitsOneSegment_WithPadding()
    {
        var segmenter = new SpeechSegmenter(new FakeVad());
        var audio = Concat(Frames(10, Silence), Frames(20, Speech), Frames(20, Silence));

        var segments = segmenter.Push(audio);

        var segment = Assert.Single(segments);
        // 6 khung đệm trước (200 ms) + 20 khung nói + 6 khung đệm sau.
        Assert.Equal(32 * 512, segment.Samples.Length);
        Assert.Null(segmenter.Flush());

        // Vị trí trong dòng âm thanh: đệm bắt đầu ở khung 4, tiếng nói ở khung 10..30.
        Assert.Equal(4 * 512, segment.StartSample);
        Assert.Equal(10 * 512, segment.SpeechStartSample);
        Assert.Equal(30 * 512, segment.SpeechEndSample);
    }

    [Fact]
    public void ShortNoise_IsDropped()
    {
        var segmenter = new SpeechSegmenter(new FakeVad());
        var audio = Concat(Frames(5, Silence), Frames(3, Speech), Frames(20, Silence));

        Assert.Empty(segmenter.Push(audio));
    }

    [Fact]
    public void ShortAnswer_160ms_IsKept_ShortNoise_96ms_StillDropped()
    {
        // GPT review 04B/06: MinSpeechMs 250→150 — trả lời cụt ("ừ", "vâng") ~160 ms không bị mất,
        // tiếng lạch cạch ~96 ms vẫn bị bỏ.
        var segmenter = new SpeechSegmenter(new FakeVad());
        var kept = Concat(Frames(10, Silence), Frames(5, Speech), Frames(20, Silence)); // 5×32ms = 160 ms
        Assert.Single(segmenter.Push(kept));

        var segmenter2 = new SpeechSegmenter(new FakeVad());
        var noise = Concat(Frames(10, Silence), Frames(3, Speech), Frames(20, Silence)); // 3×32ms = 96 ms
        Assert.Empty(segmenter2.Push(noise));
    }

    [Fact]
    public void LongSpeech_IsCut_AtMaxLength()
    {
        var segmenter = new SpeechSegmenter(new FakeVad());
        var audio = Frames(600, Speech); // 19,2 giây

        var segments = segmenter.Push(audio);
        var rest = segmenter.Flush();

        var first = Assert.Single(segments);
        Assert.True(first.DurationMs <= 15000);
        Assert.NotNull(rest);
        Assert.Equal(600 * 512, first.Samples.Length + rest!.Samples.Length);
        // Đoạn sau nối tiếp ngay đoạn trước.
        Assert.Equal(first.StartSample + first.Samples.Length, rest.StartSample);
        Assert.Equal(rest.StartSample, rest.SpeechStartSample);
    }

    [Fact]
    public void LongSpeech_SoftCut_CutsAtWeakestFrame_AndKeepsRest()
    {
        // Giới hạn 6 s = 187 khung. Nói liền, có một chỗ ngắt nhỏ (xác suất 0,4, vẫn tính là nói) ở khung 150.
        var opts = new SpeechSegmenterOptions { MaxSpeechMs = 6000, CutAtSoftestPause = true };
        var segmenter = new SpeechSegmenter(new FakeVad(), opts);
        var audio = Concat(Frames(150, Speech), Frames(1, 0.4f), Frames(200, Speech));

        var segments = segmenter.Push(audio);
        var rest = segmenter.Flush();

        var first = segments[0];
        Assert.Equal(151 * 512, first.Samples.Length); // cắt ngay sau chỗ ngắt
        Assert.Equal(0, first.StartSample);
        Assert.Equal(first.StartSample + first.Samples.Length, segments.Count > 1 ? segments[1].StartSample : rest!.StartSample);
        long total = segments.Sum(s => (long)s.Samples.Length) + (rest?.Samples.Length ?? 0);
        Assert.Equal(351 * 512, total); // không mất mẫu nào
        Assert.All(segments, s => Assert.True(s.DurationMs <= 6000 + 32));
    }

    [Fact]
    public void Snapshot_ReturnsCurrentSpeech_WhileSpeaking()
    {
        var segmenter = new SpeechSegmenter(new FakeVad());
        Assert.Null(segmenter.SnapshotCurrent());
        Assert.False(segmenter.IsSpeaking);

        segmenter.Push(Concat(Frames(10, Silence), Frames(20, Speech)));

        Assert.True(segmenter.IsSpeaking);
        var snap = segmenter.SnapshotCurrent();
        Assert.NotNull(snap);
        Assert.Equal((6 + 20) * 512, snap!.Length); // đệm trước 6 khung + 20 khung nói
        Assert.Equal(20 * 512 * 1000.0 / 16000, segmenter.CurrentSpeechMs, 3);

        segmenter.Push(Frames(20, Silence)); // chốt đoạn
        Assert.False(segmenter.IsSpeaking);
        Assert.Null(segmenter.SnapshotCurrent());
    }

    [Fact]
    public void LongSpeech_HardCut_IsDefault()
    {
        var segmenter = new SpeechSegmenter(new FakeVad(), new SpeechSegmenterOptions { MaxSpeechMs = 6000 });
        var audio = Concat(Frames(150, Speech), Frames(1, 0.4f), Frames(200, Speech));

        var first = segmenter.Push(audio)[0];

        Assert.Equal(187 * 512, first.Samples.Length);
    }

    [Fact]
    public void OddChunkSizes_GiveSameSegments()
    {
        var audio = Concat(Frames(10, Silence), Frames(20, Speech), Frames(20, Silence), Frames(15, Speech), Frames(20, Silence));

        var whole = new SpeechSegmenter(new FakeVad()).Push(audio);

        var chunked = new SpeechSegmenter(new FakeVad());
        var parts = new List<SpeechSegment>();
        for (int offset = 0; offset < audio.Length; offset += 300)
            parts.AddRange(chunked.Push(audio.AsSpan(offset, Math.Min(300, audio.Length - offset))));

        Assert.Equal(2, whole.Count);
        Assert.Equal(whole.Select(s => s.Samples.Length), parts.Select(s => s.Samples.Length));
    }

    [Fact]
    public void SegmentEndTimestamp_ComesFromClock()
    {
        long now = 1234;
        var segmenter = new SpeechSegmenter(new FakeVad(), clock: () => now);

        var segment = Assert.Single(segmenter.Push(Concat(Frames(20, Speech), Frames(20, Silence))));

        Assert.Equal(1234, segment.EndTimestamp);
    }
}
