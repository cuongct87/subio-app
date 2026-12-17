using Subio.Core.Audio;

namespace Subio.Tests;

public class StreamingResamplerTests
{
    [Fact]
    public void Stereo48k_ToMono16k_AveragesChannels_AndKeepsDuration()
    {
        var resampler = new StreamingResampler(new AudioFormat(48000, 2));
        var input = new float[48000 * 2]; // 1 giây
        for (int i = 0; i < input.Length; i += 2)
        {
            input[i] = 0.5f;
            input[i + 1] = 0.1f;
        }

        var output = resampler.Process(input);

        Assert.InRange(output.Length, 15999, 16000);
        Assert.All(output, s => Assert.Equal(0.3f, s, 5));
    }

    [Fact]
    public void ChunkedInput_GivesSameResultAsOneBlock()
    {
        var format = new AudioFormat(44100, 1);
        var signal = Enumerable.Range(0, 44100).Select(i => (float)Math.Sin(i * 0.01)).ToArray();

        var whole = new StreamingResampler(format).Process(signal);

        var chunked = new StreamingResampler(format);
        var parts = new List<float>();
        for (int offset = 0; offset < signal.Length; offset += 441)
            parts.AddRange(chunked.Process(signal.AsSpan(offset, Math.Min(441, signal.Length - offset))));

        Assert.Equal(whole.Length, parts.Count);
        for (int i = 0; i < whole.Length; i++) Assert.Equal(whole[i], parts[i], 4);
    }

    [Fact]
    public void Mono16k_PassesThrough()
    {
        var resampler = new StreamingResampler(new AudioFormat(16000, 1));
        var input = new[] { 0.1f, -0.2f, 0.3f };
        Assert.Equal(input, resampler.Process(input));
    }
}
