using System.Globalization;
using System.Text;

namespace Subio.Core.Translation;

/// <summary>Một câu phụ đề có mốc thời gian để xuất file.</summary>
/// <param name="StartMs">Bắt đầu trên đồng hồ âm thanh (xem <see cref="SubtitleEntry.AudioStartMs"/>).</param>
/// <param name="EndMs">Kết thúc.</param>
/// <param name="Original">Lời thoại gốc.</param>
/// <param name="Translation">Bản dịch (bắt buộc có — câu chưa dịch không xuất).</param>
public readonly record struct TimedSubtitle(double StartMs, double EndMs, string Original, string Translation);

/// <summary>
/// Nhiệm vụ 04B mục 3: xuất phụ đề ra file SRT / VTT.
/// <b>Giới hạn:</b> mốc thời gian là ĐỒNG HỒ ÂM THANH (vị trí mẫu kể từ lúc bắt đầu bắt tiếng),
/// không phải playhead của video — không tính pause / tua / đổi tốc độ. File chỉ đồng bộ video
/// khi video phát liên tục tốc độ 1× và Subio bắt đầu nghe từ đầu; xem lại giữa chừng sẽ lệch.
/// Chỉ xuất những câu có đủ mốc và đã có bản dịch.
/// </summary>
public static class SubtitleFileExporter
{
    /// <summary>Dựng nội dung SRT. Câu thiếu mốc / thiếu bản dịch bị bỏ qua.</summary>
    public static string BuildSrt(IEnumerable<TimedSubtitle> entries) => Build(entries, srt: true);

    /// <summary>Dựng nội dung WebVTT.</summary>
    public static string BuildVtt(IEnumerable<TimedSubtitle> entries) => Build(entries, srt: false);

    private static string Build(IEnumerable<TimedSubtitle> entries, bool srt)
    {
        var valid = entries
            .Where(e => e.Translation.Length > 0 && e.StartMs >= 0 && e.EndMs > e.StartMs)
            .OrderBy(e => e.StartMs)
            .Select(e => new TimedSubtitle(e.StartMs, Math.Max(e.EndMs, e.StartMs + 300), e.Original, e.Translation))
            .ToList();

        var sb = new StringBuilder();
        sb.Append(srt ? "" : "WEBVTT\n\n");
        for (int i = 0; i < valid.Count; i++)
        {
            var e = valid[i];
            sb.Append(i + 1).Append('\n');
            sb.Append(Stamp(e.StartMs, srt)).Append(" --> ").Append(Stamp(e.EndMs, srt)).Append('\n');
            sb.Append(e.Translation.Replace('\r', ' ').Replace('\n', ' ')).Append("\n\n");
        }
        return sb.ToString();
    }

    /// <summary>
    /// Ghi cả .srt và .vtt cạnh file bộ nhớ (cùng tên gốc). Trả về đường dẫn file .srt.
    /// <paramref name="sessionStamp"/>: dấu phiên (vd "20261129-1830") — khi có, file ra
    /// <c>&lt;tên&gt;-&lt;stamp&gt;.srt/.vtt</c> để phiên xem MỘT PHẦN không ghi đè file của
    /// phiên trước (GPT review 04B: timeline chỉ đúng trong một phiên liên tục).
    /// </summary>
    public static string WriteBoth(string memoryFilePath, IEnumerable<TimedSubtitle> entries, string? sessionStamp = null)
    {
        string srtPath, vttPath;
        if (sessionStamp is { Length: > 0 })
        {
            string stamped = $"{Path.GetFileNameWithoutExtension(memoryFilePath)}-{sessionStamp}";
            srtPath = Path.Combine(Path.GetDirectoryName(memoryFilePath)!, stamped + ".srt");
            vttPath = Path.Combine(Path.GetDirectoryName(memoryFilePath)!, stamped + ".vtt");
        }
        else
        {
            srtPath = Path.ChangeExtension(memoryFilePath, ".srt");
            vttPath = Path.ChangeExtension(memoryFilePath, ".vtt");
        }
        File.WriteAllText(srtPath, BuildSrt(entries), new UTF8Encoding(false));
        File.WriteAllText(vttPath, BuildVtt(entries), new UTF8Encoding(false));
        return srtPath;
    }

    private static string Stamp(double ms, bool srt)
    {
        long ticks = (long)Math.Max(0, ms);
        long h = ticks / 3_600_000, m = ticks / 60_000 % 60, s = ticks / 1000 % 60, milli = ticks % 1000;
        char sep = srt ? ',' : '.';
        return string.Create(CultureInfo.InvariantCulture, $"{h:00}:{m:00}:{s:00}{sep}{milli:000}");
    }
}
