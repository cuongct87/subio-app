namespace Subio.Core.Download;

/// <summary>
/// Nơi tải model công khai cho người dùng (founder chốt 20/11/2026, phan-hoi/2026-11-20-moc-3-tra-loi.md).
/// Đổi nơi tải / phiên bản model: chỉ sửa ở đây (và SHA-256 trong <see cref="Asr.SenseVoiceModel"/> nếu file đổi).
/// </summary>
public static class ModelSources
{
    /// <summary>
    /// GitHub Release ở repo công khai cuongct87/subio-models: SenseVoice-Small int8 tự chuyển từ trọng số chính thức
    /// (run 44729161849 của quy trình sensevoice-onnx.yml), kèm giấy phép và nguồn gốc.
    /// </summary>
    public const string SenseVoiceRelease = "https://github.com/cuongct87/subio-models/releases/download/sensevoice-small-int8-v1/";

    public static Uri SenseVoiceFile(string fileName) => new(SenseVoiceRelease + fileName);
}
