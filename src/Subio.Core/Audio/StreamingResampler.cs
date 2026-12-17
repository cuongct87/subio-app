namespace Subio.Core.Audio;

/// <summary>
/// Đổi âm thanh nhiều kênh, tần số bất kỳ thành mono ở tần số đích (mặc định 16 kHz)
/// bằng nội suy tuyến tính. Giữ trạng thái giữa các lần gọi để không bị hở ở ranh giới khối.
/// </summary>
public sealed class StreamingResampler
{
    private readonly int _channels;
    private readonly double _step;
    private double _position;
    private float _lastSample;

    public StreamingResampler(AudioFormat input, int outputSampleRate = 16000)
    {
        if (input.SampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(input), "SampleRate phải > 0.");
        if (input.Channels <= 0) throw new ArgumentOutOfRangeException(nameof(input), "Channels phải > 0.");
        if (outputSampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(outputSampleRate));

        _channels = input.Channels;
        _step = (double)input.SampleRate / outputSampleRate;
        OutputSampleRate = outputSampleRate;
    }

    public int OutputSampleRate { get; }

    /// <summary>Việc 16 (lỗi 3): xóa mẫu thừa khi tua / đổi video để không lẫn âm thanh cũ.</summary>
    public void Reset()
    {
        _position = 0;
        _lastSample = 0;
    }

    public float[] Process(ReadOnlySpan<float> interleaved)
    {
        int frames = interleaved.Length / _channels;
        if (frames == 0) return [];

        var mono = new float[frames];
        for (int f = 0; f < frames; f++)
        {
            float sum = 0;
            int baseIndex = f * _channels;
            for (int c = 0; c < _channels; c++) sum += interleaved[baseIndex + c];
            mono[f] = sum / _channels;
        }

        if (_step == 1.0) return mono;

        // Chỉ số -1 là mẫu cuối của khối trước (_lastSample), 0..frames-1 là khối hiện tại.
        var output = new List<float>((int)(frames / _step) + 2);
        while (true)
        {
            int i0 = (int)Math.Floor(_position);
            int i1 = i0 + 1;
            if (i1 > frames - 1) break;

            float a = i0 < 0 ? _lastSample : mono[i0];
            float b = mono[i1];
            output.Add((float)(a + (b - a) * (_position - i0)));
            _position += _step;
        }

        _position -= frames;
        _lastSample = mono[frames - 1];
        return output.ToArray();
    }
}
