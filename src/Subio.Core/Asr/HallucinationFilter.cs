using System.Text.RegularExpressions;

namespace Subio.Core.Asr;

/// <summary>
/// Bỏ "chữ bịa" của Whisper: những câu model tự thêm vào dù không ai nói (thường học từ phụ đề YouTube).
/// - Chú thích người làm phụ đề ("(字幕:JT)", "字幕由…提供"…): luôn bỏ, vì không bao giờ là lời nói.
/// - Câu chào kết video ("ご視聴ありがとうございました", "Thank you for watching"…): chỉ bỏ khi đoạn đó
///   gần như không có tiếng nói (dưới <see cref="LowSpeechMs"/>), vì người thật cũng có thể nói câu này.
/// - Chuỗi lặp vô nghĩa ("んんんん", "ああああ", "啊啊啊啊"): rút về rỗng nếu chỉ có thế, hoặc bỏ phần lặp.
/// </summary>
public static class HallucinationFilter
{
    /// <summary>Đoạn có tiếng nói ngắn hơn mức này thì coi là "gần như không có tiếng nói".</summary>
    public const double LowSpeechMs = 1500;

    /// <summary>Chú thích người làm phụ đề: luôn bỏ.</summary>
    public static readonly Regex[] CreditPatterns =
    [
        // (字幕:JT) / （字幕：xxx） / [字幕 xxx]
        new(@"[\(（\[【]\s*(字幕|字幕組|字幕组|자막|字幕制作|字幕製作|翻译|翻譯|Subtitles?)\s*[:：]?[^\)）\]】]*[\)）\]】]", RegexOptions.IgnoreCase),
        // 字幕由 Amara.org 社区提供 / 字幕製作：xxx / 中文字幕：xxx (tới hết câu)
        new(@"(中文)?(字幕|字幕組|字幕组)\s*(由|提供|製作|制作|:|：|by)[^。！？!?\n]*[。！？!?]?", RegexOptions.IgnoreCase),
        // Dấu chấm nằm giữa chữ (Amara.org) không phải hết câu: (?:[^.!?\n]|\.(?=\S))*
        new(@"(Subtitles?|Captions?)\s+by\s+(?:[^.!?\n]|\.(?=\S))*[.!?]?", RegexOptions.IgnoreCase),
        new(@"Amara\.org(?:[^.!?。\n]|\.(?=\S))*[.!?。]?", RegexOptions.IgnoreCase),
        // 자막 제공: xxx / 한글자막 by xxx
        new(@"(한글\s*)?자막\s*(제공|제작|by)\s*[:：]?[^.!?\n]*[.!?]?", RegexOptions.IgnoreCase),
    ];

    /// <summary>Câu chào kết video: chỉ bỏ khi gần như không có tiếng nói.</summary>
    public static readonly Regex[] OutroPatterns =
    [
        new(@"ご視聴(いただき)?ありがとうございました[。!！]?"),
        new(@"チャンネル登録(よろしくお願いします|お願いします)?[。!！]?"),
        new(@"(시청|구독)(해\s*주셔서|해주셔서)\s*감사합니다[.!]?"),
        new(@"구독과\s*좋아요[^.!?\n]*[.!?]?"),
        new(@"(请|請)?不吝(点赞|點讚)[^。！？!?\n]*[。！？!?]?"),
        new(@"(谢谢|謝謝)(大家)?(观看|觀看|收看)[。！!]?"),
        new(@"(明镜|明鏡)(与|與)(点点|點點)栏目"),
        new(@"Thank(s| you) (so much )?for watching[.!]?", RegexOptions.IgnoreCase),
        new(@"(Please )?(don't forget to )?(like and )?subscribe[^.!?\n]*[.!?]?", RegexOptions.IgnoreCase),
    ];

    // Một ký tự lặp từ 4 lần trở lên (んんんん, ああああ, 啊啊啊啊, ………).
    private static readonly Regex RepeatedChar = new(@"(\p{L}|\p{P})\1{3,}");

    // Cụm 2–12 ký tự lặp từ 4 lần trở lên ("はいはいはいはい", "谢谢谢谢谢谢谢谢").
    private static readonly Regex RepeatedChunk = new(@"(.{2,12}?)\1{3,}");

    /// <param name="text">Chữ Whisper trả về cho một đoạn.</param>
    /// <param name="speechMs">Thời lượng có tiếng nói của đoạn theo VAD (ms).</param>
    /// <returns>Chữ đã lọc; rỗng nếu cả đoạn là chữ bịa.</returns>
    public static string Clean(string text, double speechMs)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        string s = text;

        foreach (var re in CreditPatterns) s = re.Replace(s, "");

        if (speechMs < LowSpeechMs)
            foreach (var re in OutroPatterns) s = re.Replace(s, "");

        s = RepeatedChar.Replace(s, "");
        s = RepeatedChunk.Replace(s, "$1");

        s = Regex.Replace(s, @"\s{2,}", " ").Trim();
        // Chỉ còn dấu câu / khoảng trắng thì coi như rỗng.
        return Regex.IsMatch(s, @"[\p{L}\p{N}]") ? s : "";
    }
}
