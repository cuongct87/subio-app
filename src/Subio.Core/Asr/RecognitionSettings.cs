namespace Subio.Core.Asr;

public enum ChineseScript
{
    Simplified,
    Traditional,
}

/// <summary>Ngôn ngữ người dùng chọn cho video (Mốc 2: chọn sẵn thì ít lỗi hơn và Whisper chạy nhanh hơn).</summary>
public sealed record VideoLanguage(string Code, string DisplayName)
{
    public const string Auto = "auto";

    public static IReadOnlyList<VideoLanguage> All { get; } =
    [
        new(Auto, "Tự động"),
        new("ja", "Tiếng Nhật"),
        new("zh", "Tiếng Trung"),
        new("ko", "Tiếng Hàn"),
        new("en", "Tiếng Anh"),
        new("es", "Tiếng Tây Ban Nha"),
    ];
}

/// <summary>Cách cấu hình Whisper theo lựa chọn của người dùng.</summary>
public static class RecognitionSettings
{
    /// <summary>
    /// Câu mồi ép kiểu chữ tiếng Trung. Mốc 2 đo: câu mồi giản thể làm CER tiếng Trung giảm 21,3% → 10,7%
    /// (model base), vì không có mồi thì Whisper trộn giản thể và phồn thể trong cùng câu.
    /// </summary>
    public static string ChinesePrompt(ChineseScript script) => script switch
    {
        ChineseScript.Traditional => "以下是國語的句子，使用繁體中文。",
        _ => "以下是普通话的句子，使用简体中文。",
    };

    /// <summary>Tùy chọn giải mã cho ngôn ngữ đã chọn. Chỉ đặt câu mồi khi chọn tiếng Trung.</summary>
    public static WhisperDecodeOptions DecodeOptions(string languageCode, ChineseScript script) =>
        languageCode == "zh"
            ? WhisperDecodeOptions.Default with { Prompt = ChinesePrompt(script) }
            : WhisperDecodeOptions.Default;
}
