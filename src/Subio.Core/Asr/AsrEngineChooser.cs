namespace Subio.Core.Asr;

public enum AsrEngine
{
    Whisper,
    SenseVoice,
}

/// <summary>
/// Chọn model nghe theo ngôn ngữ video (founder chốt 20/11/2026, phan-hoi/2026-11-20-chot-sensevoice.md):
/// Nhật / Trung / Anh / Hàn / Tự nhận diện → SenseVoice; tiếng khác → Whisper.
/// Tiếng Trung phồn thể cũng dùng SenseVoice, rồi đổi chữ bằng <see cref="ChineseConverter"/> (founder duyệt, Mốc 3).
/// </summary>
public static class AsrEngineChooser
{
    public static AsrEngine Choose(string languageCode, ChineseScript script)
    {
        return SenseVoiceTranscriber.SupportedLanguages.Contains(languageCode) ? AsrEngine.SenseVoice : AsrEngine.Whisper;
    }
}
