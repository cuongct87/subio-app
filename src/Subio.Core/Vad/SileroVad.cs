using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Subio.Core.Vad;

/// <summary>
/// Silero VAD (v5) chạy qua OnnxRuntime, 16 kHz, khung 512 mẫu.
/// Cách gọi theo ví dụ C# chính thức của silero-vad: ghép 64 mẫu ngữ cảnh trước mỗi khung.
/// </summary>
public sealed class SileroVad : IVoiceActivityDetector, IDisposable
{
    private const int SampleRate = 16000;
    private const int ContextSize = 64;
    private const int StateSize = 2 * 1 * 128;

    private readonly InferenceSession _session;
    private readonly float[] _input = new float[ContextSize + 512];
    private float[] _state = new float[StateSize];
    private readonly DenseTensor<long> _sr = new(new[] { (long)SampleRate }, new[] { 1 });

    public SileroVad(string modelPath)
    {
        OnnxRuntimeLoader.EnsureBundledLibrary();
        var options = new SessionOptions
        {
            InterOpNumThreads = 1,
            IntraOpNumThreads = 1,
            EnableCpuMemArena = true,
        };
        _session = new InferenceSession(modelPath, options);
    }

    public int FrameSize => 512;

    public float Predict(ReadOnlySpan<float> frame)
    {
        if (frame.Length != FrameSize)
            throw new ArgumentException($"Khung phải có đúng {FrameSize} mẫu.", nameof(frame));

        // _input[0..64) đang giữ 64 mẫu cuối của khung trước.
        frame.CopyTo(_input.AsSpan(ContextSize));

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("input", new DenseTensor<float>(_input.ToArray(), new[] { 1, _input.Length })),
            NamedOnnxValue.CreateFromTensor("sr", _sr),
            NamedOnnxValue.CreateFromTensor("state", new DenseTensor<float>(_state, new[] { 2, 1, 128 })),
        };

        using var outputs = _session.Run(inputs);
        float probability = outputs.First(o => o.Name == "output").AsTensor<float>().GetValue(0);
        _state = outputs.First(o => o.Name == "stateN").AsTensor<float>().ToArray();

        Array.Copy(_input, _input.Length - ContextSize, _input, 0, ContextSize);
        return probability;
    }

    public void Reset()
    {
        _state = new float[StateSize];
        Array.Clear(_input);
    }

    public void Dispose() => _session.Dispose();
}
