namespace Subio.Core.Display;

/// <summary>
/// Bản hoàn chỉnh (A5): chọn chữ trắng hay chữ đậm theo độ sáng hình ngay quanh phụ đề.
/// Đo 2–3 lần / giây. Chống nhấp nháy bằng hai ngưỡng (sáng hơn <see cref="DarkFrom"/> mới đổi sang chữ đậm,
/// tối hơn <see cref="WhiteFrom"/> mới đổi lại chữ trắng) và phải thấy <see cref="SamplesToSwitch"/> lần liền nhau.
/// Không phụ thuộc WPF để test được.
/// </summary>
public sealed class AutoTextColor
{
    /// <summary>Độ sáng trung bình (0–255) từ mức này trở lên: nền sáng → chữ đậm. Nền kem / trắng ~200–245.</summary>
    public const double DarkFrom = 165;

    /// <summary>Đang chữ đậm, độ sáng xuống dưới mức này mới về chữ trắng (khoảng giữa hai ngưỡng: giữ nguyên).</summary>
    public const double WhiteFrom = 125;

    /// <summary>Số lần đo liền nhau phải cùng ý mới đổi màu (~0,8 s ở nhịp 400 ms).</summary>
    public const int SamplesToSwitch = 2;

    private int _agree;

    /// <summary>true = đang dùng chữ đậm (nền sáng). Bắt đầu bằng chữ trắng.</summary>
    public bool Dark { get; private set; }

    /// <summary>
    /// 04B/05: độ sáng đo được nằm trong vùng trung gian (giữa <see cref="WhiteFrom"/> và <see cref="DarkFrom"/>)
    /// — không rõ nền sáng hay tối. SubtitleWindow thêm viền tương phản mỏng khi cờ này bật.
    /// </summary>
    public bool Uncertain { get; private set; }

    /// <summary>Thêm một lần đo. Trả true nếu màu vừa đổi.</summary>
    public bool Update(double meanLuma)
    {
        if (double.IsNaN(meanLuma)) { Uncertain = false; return false; }
        Uncertain = meanLuma > WhiteFrom && meanLuma < DarkFrom;
        bool want = Dark ? meanLuma >= WhiteFrom : meanLuma >= DarkFrom;
        if (want == Dark) { _agree = 0; return false; }
        if (++_agree < SamplesToSwitch) return false;
        _agree = 0;
        Dark = want;
        return true;
    }

    public void Reset()
    {
        Dark = false;
        Uncertain = false;
        _agree = 0;
    }

    /// <summary>Độ sáng trung bình (Rec. 601) của ảnh 32 bit BGRA. NaN nếu rỗng.</summary>
    public static double MeanLuma(ReadOnlySpan<byte> bgra)
    {
        int pixels = bgra.Length / 4;
        if (pixels == 0) return double.NaN;
        double sum = 0;
        for (int i = 0; i < pixels * 4; i += 4)
            sum += 0.114 * bgra[i] + 0.587 * bgra[i + 1] + 0.299 * bgra[i + 2];
        return sum / pixels;
    }
}
