using Subio.Core.Asr;
using Subio.Core.Audio;
using Subio.Core.Pipeline;
using Subio.Core.Vad;

namespace Subio.Tests;

/// <summary>
/// GPT review 30/11: vòng đời watchdog — treo phải re-arm, dừng/đổi video không được treo
/// và watchdog không được re-arm sau khi pipeline đã dừng.
/// </summary>
public class WatchdogTests
{
    private sealed class FakeVad : IVoiceActivityDetector
    {
        public int FrameSize => 512;
        public float Predict(ReadOnlySpan<float> frame) => 0f;
        public void Reset() { }
    }

    private sealed class FakeTranscriber : ITranscriber
    {
        public Task<TranscriptionResult> TranscribeAsync(float[] samples16kMono, CancellationToken cancellationToken) =>
            Task.FromResult(new TranscriptionResult("", null));
    }

    /// <summary>Nguồn giả: đẩy chunk theo yêu cầu; Rearm chỉ đếm, không cần audio thật.</summary>
    private sealed class FakeSource : IAudioSource, IAudioSourceRearm
    {
        public AudioFormat Format { get; private set; } = new(16000, 1);
        public event EventHandler<AudioDataEventArgs>? DataAvailable;
        public event EventHandler<Exception?>? Stopped;
        public int RearmCount;
        public int PushCount;

        public void Push() { PushCount++; DataAvailable?.Invoke(this, new AudioDataEventArgs(new float[512])); }
        public void Start() { }
        public void Stop() { }
        public void Rearm() => RearmCount++;
        public void Dispose() { }
    }

    private static TranscriptionPipeline Make(FakeSource src) =>
        new(src, new FakeVad(), new FakeTranscriber(), new PipelineOptions { PartialIntervalMs = 0 });

    [Fact]
    public async Task Watchdog_Rearms_When_Audio_Stalls()
    {
        var src = new FakeSource();
        await using var pipe = Make(src);
        var stalled = new TaskCompletionSource();
        pipe.AudioStalled += (_, _) => stalled.TrySetResult();
        pipe.Start();
        src.Push();
        // Không đẩy thêm >1,5 s: watchdog phải re-arm (stall 1,5 s + poll 0,4 s → chờ tối đa ~3 s).
        var done = await Task.WhenAny(stalled.Task, Task.Delay(6000));
        Assert.Same(stalled.Task, done);
        Assert.True(src.RearmCount >= 1, "watchdog phải gọi Rearm khi nguồn im");
    }

    [Fact]
    public async Task StopAsync_Khong_Tre_Va_Khong_Rearm_Sau_Khi_Dung()
    {
        var src = new FakeSource();
        var pipe = Make(src);
        pipe.Start();
        src.Push();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await pipe.StopAsync();
        sw.Stop();
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5), $"StopAsync mất {sw.Elapsed} — watchdog chưa được hủy/await đúng");
        // Sau khi dừng: không chunk mới → không được re-arm thêm.
        int rearms = src.RearmCount;
        await Task.Delay(2200);
        Assert.Equal(rearms, src.RearmCount);
        await pipe.DisposeAsync();
    }
}
