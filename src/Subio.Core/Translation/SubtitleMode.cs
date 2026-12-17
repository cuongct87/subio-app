namespace Subio.Core.Translation;

/// <summary>Kiểu phụ đề (yêu cầu founder 20/11/2026). Đổi được ngay khi đang nghe.</summary>
public enum SubtitleMode
{
    /// <summary>Chỉ tiếng Việt (mặc định).</summary>
    Vietnamese,

    /// <summary>Chỉ tiếng gốc.</summary>
    Original,

    /// <summary>Song ngữ: gốc trên, Việt dưới.</summary>
    Bilingual,
}

public static class SubtitleModes
{
    public static string DisplayName(SubtitleMode mode) => mode switch
    {
        SubtitleMode.Original => "Tiếng gốc",
        SubtitleMode.Bilingual => "Song ngữ",
        _ => "Tiếng Việt",
    };

    /// <summary>Thứ tự khi bấm nút / phím tắt: Việt → Gốc → Song ngữ → Việt.</summary>
    public static SubtitleMode Next(SubtitleMode mode) => mode switch
    {
        SubtitleMode.Vietnamese => SubtitleMode.Original,
        SubtitleMode.Original => SubtitleMode.Bilingual,
        _ => SubtitleMode.Vietnamese,
    };
}
