using OpenccNetLib;

namespace Subio.Core.Asr;

/// <summary>
/// Đổi chữ Trung giản thể → phồn thể kiểu Đài Loan có từ ngữ (cấu hình OpenCC "s2twp", ví dụ 软件 → 軟體),
/// vì SenseVoice chỉ ra chữ giản thể (founder duyệt 20/11/2026, phan-hoi/2026-11-20-moc-3-tra-loi.md).
/// Thư viện OpenccNetLib 1.7.1 (MIT), từ điển của dự án OpenCC (Apache 2.0).
/// </summary>
public static class ChineseConverter
{
    private static readonly Lazy<Opencc> S2Twp = new(() => new Opencc(OpenccConfig.S2Twp), isThreadSafe: true);

    public static string ToTraditional(string simplified) => S2Twp.Value.Convert(simplified, punctuation: true);
}
