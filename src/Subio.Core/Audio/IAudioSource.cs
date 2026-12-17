namespace Subio.Core.Audio;

/// <summary>Định dạng âm thanh float, các kênh xen kẽ (interleaved).</summary>
public readonly record struct AudioFormat(int SampleRate, int Channels);

public sealed class AudioDataEventArgs : EventArgs
{
    public AudioDataEventArgs(float[] samples) => Samples = samples;

    /// <summary>Mẫu float trong khoảng [-1, 1], các kênh xen kẽ.</summary>
    public float[] Samples { get; }
}

/// <summary>
/// Nguồn âm thanh. Phần lõi chỉ biết interface này; tầng nền tảng
/// (Windows, sau này Android) cung cấp lớp cụ thể.
/// </summary>
public interface IAudioSource : IDisposable
{
    /// <summary>Định dạng thật của dữ liệu. Chỉ có giá trị sau khi Start() chạy xong.</summary>
    AudioFormat Format { get; }

    event EventHandler<AudioDataEventArgs>? DataAvailable;

    /// <summary>Báo nguồn đã dừng. Tham số khác null nghĩa là dừng vì lỗi.</summary>
    event EventHandler<Exception?>? Stopped;

    void Start();

    void Stop();
}

/// <summary>
/// Giai đoạn 1 (founder 30/11): nguồn âm thanh có thể TỰ re-arm khi treo — dừng luồng bắt
/// mà KHÔNG bắn sự kiện Stopped (pipeline vẫn sống), rồi bắt lại. Tuỳ chọn: pipeline chỉ
/// re-arm được với nguồn cài interface này.
/// </summary>
public interface IAudioSourceRearm
{
    /// <summary>Dừng luồng hiện tại (im lặng) rồi bắt đầu lại. Ném lỗi nếu không re-arm được.</summary>
    void Rearm();
}
