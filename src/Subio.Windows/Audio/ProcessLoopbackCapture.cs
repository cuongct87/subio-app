using System.Diagnostics;
using System.Runtime.InteropServices;
using Subio.Core.Audio;
using Subio.Windows.Interop;
using static Subio.Windows.Interop.CoreAudioConstants;

namespace Subio.Windows.Audio;

/// <summary>
/// Bắt tiếng của đúng một tiến trình (và các tiến trình con) bằng WASAPI Process Loopback.
/// Cần Windows 10 build 20348 trở lên hoặc Windows 11.
/// Toàn bộ COM chạy trên một luồng MTA riêng.
/// </summary>
public sealed class ProcessLoopbackCapture : IAudioSource, IAudioSourceRearm
{
    // Thử 16 kHz mono trước (Windows tự chuyển định dạng, đỡ phải resample);
    // nếu không được thì lấy 48 kHz stereo, phần lõi tự resample.
    private static readonly AudioFormat[] CandidateFormats = [new(16000, 1), new(48000, 2), new(44100, 2)];

    /// <summary>Không có gói nào trong khoảng này thì tự chèn im lặng để VAD chốt được đoạn.</summary>
    private const int SilenceGapMs = 100;

    public const int MinimumBuild = 20348;

    public static bool IsSupported => Environment.OSVersion.Version.Build >= MinimumBuild;

    private readonly uint _processId;
    private Thread? _thread;
    private volatile bool _stopRequested;
    private readonly ManualResetEvent _started = new(false);
    private Exception? _startError;

    public ProcessLoopbackCapture(int processId)
    {
        if (IntPtr.Size != 8) throw new PlatformNotSupportedException("Subio cần chạy ở chế độ 64-bit.");
        if (!IsSupported)
            throw new PlatformNotSupportedException(
                $"Bắt tiếng theo từng app cần Windows 11 hoặc Windows 10 build {MinimumBuild} trở lên. Máy này: build {Environment.OSVersion.Version.Build}.");
        _processId = (uint)processId;
    }

    public AudioFormat Format { get; private set; }

    public event EventHandler<AudioDataEventArgs>? DataAvailable;

    public event EventHandler<Exception?>? Stopped;

    public void Start()
    {
        if (_thread is not null) throw new InvalidOperationException("Đã bắt đầu rồi.");
        _thread = new Thread(CaptureThread) { IsBackground = true, Name = "Subio ProcessLoopback" };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
        _started.WaitOne();
        if (_startError is not null)
        {
            _thread.Join();
            throw new InvalidOperationException($"Không bắt được tiếng của tiến trình {_processId}: {_startError.Message}", _startError);
        }
    }

    public void Stop()
    {
        _stopRequested = true;
        if (_thread is not null && _thread != Thread.CurrentThread) _thread.Join(2000);
    }

    // Giai đoạn 1 (founder 30/11): re-arm khi pipeline treo — dừng luồng bắt mà không bắn
    // Stopped (pipeline giữ kênh âm thanh), rồi Start lại từ đầu.
    private volatile bool _expectRestart;

    public void Rearm()
    {
        _expectRestart = true;
        try { Stop(); }
        finally
        {
            // GPT review 30/11: Join(2000) trong Stop() có thể timeout — chờ luồng capture cũ
            // thoát trước khi tạo luồng mới, NHƯNG không Join vô hạn: treo trong COM call thì
            // ném lỗi để watchdog/pipeline quyết định (fault → tự dựng lại pipeline),
            // không được để hai luồng capture cùng ghi DataAvailable.
            if (_thread is { IsAlive: true } t && !t.Join(TimeSpan.FromSeconds(5)))
                throw new TimeoutException($"Luồng capture cũ (PID {_processId}) không thoát sau 5 s — không re-arm được.");
            _expectRestart = false;
        }
        _thread = null;
        _stopRequested = false;
        _startError = null;
        _started.Reset(); // ManualResetEvent: cho phép Start() mới chờ init xong như lần đầu
        Start();
    }

    public void Dispose()
    {
        Stop();
        _started.Dispose();
    }

    private void CaptureThread()
    {
        IAudioClient? client = null;
        IAudioCaptureClient? capture = null;
        Exception? runError = null;
        using var audioEvent = new AutoResetEvent(false);
        bool running = false;
        try
        {
            (client, Format) = ActivateAndInitialize();
            capture = (IAudioCaptureClient)GetService(client, IID_IAudioCaptureClient);
            Check(client.SetEventHandle(audioEvent.SafeWaitHandle.DangerousGetHandle()), "SetEventHandle");
            Check(client.Start(), "Start");
            running = true;
        }
        catch (Exception ex)
        {
            _startError = ex;
        }
        finally
        {
            _started.Set();
        }

        if (!running)
        {
            Release(capture, client);
            return;
        }

        try
        {
            long lastData = Stopwatch.GetTimestamp();
            int channels = Format.Channels;
            while (!_stopRequested)
            {
                audioEvent.WaitOne(SilenceGapMs);
                bool gotData = false;

                while (true)
                {
                    Check(capture!.GetNextPacketSize(out uint packetFrames), "GetNextPacketSize");
                    if (packetFrames == 0) break;

                    Check(capture.GetBuffer(out IntPtr data, out uint frames, out uint flags, out _, out _), "GetBuffer");
                    var samples = new float[frames * channels];
                    if ((flags & AUDCLNT_BUFFERFLAGS_SILENT) == 0 && frames > 0)
                    {
                        var pcm = new short[samples.Length];
                        Marshal.Copy(data, pcm, 0, pcm.Length);
                        for (int i = 0; i < pcm.Length; i++) samples[i] = pcm[i] / 32768f;
                    }
                    Check(capture.ReleaseBuffer(frames), "ReleaseBuffer");

                    if (samples.Length > 0)
                    {
                        DataAvailable?.Invoke(this, new AudioDataEventArgs(samples));
                        gotData = true;
                    }
                }

                long now = Stopwatch.GetTimestamp();
                if (gotData)
                {
                    lastData = now;
                }
                else
                {
                    // App đang im (tạm dừng video...): Process Loopback không gửi gói nào,
                    // nên tự chèn im lặng để VAD biết đoạn nói đã kết thúc.
                    double gapMs = (now - lastData) * 1000.0 / Stopwatch.Frequency;
                    if (gapMs >= SilenceGapMs)
                    {
                        int frames = (int)(Format.SampleRate * gapMs / 1000.0);
                        DataAvailable?.Invoke(this, new AudioDataEventArgs(new float[frames * channels]));
                        lastData = now;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            runError = ex;
        }
        finally
        {
            try { client!.Stop(); } catch { /* đã dừng hoặc thiết bị mất */ }
            Release(capture, client);
            // Re-arm: dừng có chủ đích để bắt lại — không báo Stopped (pipeline giữ kênh).
            if (!_expectRestart) Stopped?.Invoke(this, runError);
        }
    }

    private (IAudioClient Client, AudioFormat Format) ActivateAndInitialize()
    {
        Exception? lastError = null;
        foreach (var candidate in CandidateFormats)
        {
            // Mỗi lần thử cần một IAudioClient mới vì Initialize chỉ được gọi một lần.
            var client = Activate();
            var wave = WaveFormatEx.Pcm16(candidate.SampleRate, candidate.Channels);
            uint flags = AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS_EVENTCALLBACK
                       | AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY;
            int hr = client.Initialize(0 /* shared */, flags, 1_000_000 /* 100 ms */, 0, ref wave, IntPtr.Zero);
            if (hr >= 0) return (client, candidate);

            lastError = Marshal.GetExceptionForHR(hr) ?? new COMException("Initialize", hr);
            Marshal.ReleaseComObject(client);
        }
        throw lastError ?? new InvalidOperationException("Không khởi tạo được IAudioClient.");
    }

    private IAudioClient Activate()
    {
        var activationParams = new AudioClientActivationParams
        {
            ActivationType = AudioClientActivationType.ProcessLoopback,
            TargetProcessId = _processId,
            ProcessLoopbackMode = ProcessLoopbackMode.IncludeTargetProcessTree,
        };

        int paramsSize = Marshal.SizeOf<AudioClientActivationParams>();
        IntPtr paramsPtr = Marshal.AllocHGlobal(paramsSize);
        IntPtr propPtr = Marshal.AllocHGlobal(Marshal.SizeOf<PropVariantBlob>());
        try
        {
            Marshal.StructureToPtr(activationParams, paramsPtr, false);
            Marshal.StructureToPtr(new PropVariantBlob { vt = VT_BLOB, cbSize = (uint)paramsSize, pBlobData = paramsPtr }, propPtr, false);

            var handler = new ActivationHandler();
            Guid iid = IID_IAudioClient;
            Check(NativeMethods.ActivateAudioInterfaceAsync(VirtualAudioDeviceProcessLoopback, ref iid, propPtr, handler, out var operation),
                "ActivateAudioInterfaceAsync");

            if (!handler.Completed.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("Windows không trả lời yêu cầu bắt tiếng sau 5 giây.");

            Check(operation.GetActivateResult(out int activateHr, out object? iface), "GetActivateResult");
            Check(activateHr, "kích hoạt Process Loopback");
            Marshal.ReleaseComObject(operation);
            return (IAudioClient)iface!;
        }
        finally
        {
            Marshal.FreeHGlobal(propPtr);
            Marshal.FreeHGlobal(paramsPtr);
        }
    }

    private static object GetService(IAudioClient client, Guid iid)
    {
        Check(client.GetService(ref iid, out object service), "GetService");
        return service;
    }

    private static void Release(params object?[] comObjects)
    {
        foreach (var o in comObjects)
            if (o is not null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o);
    }

    private static void Check(int hr, string step)
    {
        if (hr < 0)
            throw new COMException($"WASAPI lỗi ở bước {step} (0x{hr:X8}).", hr);
    }

    [ComVisible(true)]
    private sealed class ActivationHandler : IActivateAudioInterfaceCompletionHandler, IAgileObject
    {
        public ManualResetEventSlim Completed { get; } = new(false);

        public int ActivateCompleted(IActivateAudioInterfaceAsyncOperation activateOperation)
        {
            Completed.Set();
            return 0;
        }
    }
}
