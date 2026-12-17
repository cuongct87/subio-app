using System.IO;
using System.Text.Json;
using Subio.Core;
using Subio.Core.Asr;
using Subio.Core.Translation;

namespace Subio.App;

/// <summary>Lựa chọn của người dùng, lưu ở %LOCALAPPDATA%\Subio\settings.json để lần sau mở lại vẫn nhớ.</summary>
public sealed class AppSettings
{
    public string Language { get; set; } = VideoLanguage.Auto;

    public ChineseScript ChineseScript { get; set; } = ChineseScript.Simplified;

    /// <summary>Phụ đề hiện bằng gì (founder: mặc định tiếng Việt).</summary>
    public SubtitleMode SubtitleMode { get; set; } = SubtitleMode.Vietnamese;

    /// <summary>
    /// Model Gemini dùng để dịch: "auto" (mặc định, việc 07) hoặc một model cố định chọn ở mục Nâng cao.
    /// Tên khác với ô "TranslationModel" của Mốc 3, để bản cài cũ (đã lưu "gemini-3.5-flash-lite") tự về chế độ tự động.
    /// </summary>
    public string TranslationModelChoice { get; set; } = AutoGeminiTranslator.Auto;

    /// <summary>Việc 08: khóa của ai. "auto" = tự nhận khi bấm Lưu (mặc định); hoặc mã một nơi bán (mục Nâng cao).</summary>
    public string KeyProviderChoice { get; set; } = KeyProviders.Auto;

    /// <summary>
    /// Việc 10b: dịch sớm từ chữ tạm. null = tự động (bật với khóa shop, tắt với khóa Google vì bản miễn phí chỉ 15 lần / phút).
    /// true / false = người dùng chọn ở mục Nâng cao.
    /// </summary>
    public bool? EarlyTranslation { get; set; }

    /// <summary>
    /// 04B/GPT-6: thử dịch CỤC BỘ (NLLB-200 trên máy, không tốn token) trước khi gọi API.
    /// Mặc định TẮT — founder tự bật sau khi đánh giá chất lượng. Lỗi/thiếu model → tự về API.
    /// </summary>
    public bool UseLocalTranslation { get; set; }

    /// <summary>
    /// GPT review 04B vòng 3: chế độ CHỈ dịch trên máy — tuyệt đối không gọi API trả phí,
    /// kể cả EarlyTranslator lẫn fallback. Bật thì dùng LocalTranslator trực tiếp; thiếu model
    /// → không dịch (vẫn hiện chữ gốc + bộ nhớ). Mặc định TẮT.
    /// </summary>
    public bool OfflineOnly { get; set; }

    /// <summary>Thư mục model con trong %LOCALAPPDATA%\Subio\models\dich-thu.</summary>
    public string LocalTranslationModel { get; set; } = "nllb-200-600m";

    /// <summary>Việc 11: chế độ tự động (tự bắt app phát tiếng, tự hiện / ẩn phụ đề). Mặc định bật.</summary>
    public bool AutoMode { get; set; } = true;

    /// <summary>Việc 17: kiểu chữ phụ đề (mặc định Chữ viền đen, không nền mờ).</summary>
    public Subio.Core.Display.SubtitleStyleKind SubtitleStyle { get; set; } = Subio.Core.Display.SubtitleLook.DefaultStyle;

    /// <summary>Việc 17: màu chữ (mặc định Vàng, đi kèm Chữ viền đen).</summary>
    public Subio.Core.Display.SubtitleTextColor SubtitleColor { get; set; } = Subio.Core.Display.SubtitleLook.DefaultColor;

    /// <summary>Phiên bản lựa chọn kiểu chữ (0 = trước bản hoàn chỉnh, 1 = màu Tự động, 2 = mặc định Chữ viền đen + Vàng).</summary>
    /// Để mặc định 0: file cũ không có ô này đọc ra 0. Lưu lúc nào cũng ghi số mới nhất (xem <see cref="Save"/>).
    public int LookVersion { get; set; }

    /// <summary>Việc 14: cỡ chữ (mặc định nhỏ = 75% cỡ cũ — giữ nguyên).</summary>
    public Subio.Core.Display.SubtitleTextSize SubtitleSize { get; set; } = Subio.Core.Display.SubtitleLook.DefaultSize;

    /// <summary>Việc 13: xem lại video thì hiện phụ đề đã lưu đúng lúc người bắt đầu nói. Mặc định bật.</summary>
    public bool ScriptFollow { get; set; } = true;

    /// <summary>
    /// Việc 16 (lỗi 1): không bỏ câu sớm sau 15–20 giây khi API chậm / video dài; gộp nhiều câu hơn và hiện "đang chậm N giây".
    /// Tắt trong Nâng cao để quay về hành vi 30/11.
    /// </summary>
    public bool KeepSlowSubtitles { get; set; } = true;

    /// <summary>
    /// Việc 16 (lỗi 2): cổng "video tiếng Việt" thông minh — không khóa khi có kana/chữ Hán hoặc máy nghe nhận ja/zh/ko,
    /// tự mở lại sau 45 s, và bỏ qua cổng khi người dùng đã chọn rõ ngôn ngữ nguồn. Tắt để quay về hành vi 30/11.
    /// </summary>
    public bool SmartVietnameseGate { get; set; } = true;

    /// <summary>
    /// Việc 16 (lỗi 3): khi phát hiện tua (SMTC) hoặc đổi video, xóa hàng đợi và ngữ cảnh cũ ngay, không nạp lại model.
    /// Tắt để quay về hành vi 30/11.
    /// </summary>
    public bool FastSeekReset { get; set; } = true;

    /// <summary>
    /// Việc 16 (lỗi 4): độ nhạy nghe (ngưỡng VAD). Mặc định "default" = giữ nguyên 100% thông số bản 30/11 (0,25 / 0,175).
    /// </summary>
    public string VadSensitivity { get; set; } = Subio.Core.Vad.VadSensitivityPresets.DefaultId;

    /// <summary>
    /// Việc 16 (lỗi 4): ghép mạnh hơn các câu vụn ngắn trước khi dịch (giọng nhỏ / 2–3 người nói). Mặc định TẮT (giữ như 30/11).
    /// </summary>
    public bool MergeShortFragments { get; set; }

    /// <summary>
    /// Việc 16 (lỗi 5): ép đẩy lại phụ đề lên trên video toàn màn hình (kể cả Media Player qua ApplicationFrameWindow).
    /// Tắt để quay về hành vi 30/11.
    /// </summary>
    public bool AggressiveFullscreenTopmost { get; set; } = true;

    /// <summary>Việc 11: đã hỏi khách "mở Subio cùng Windows" lần đầu chưa (mặc định không mở cùng Windows).</summary>
    public bool StartupAsked { get; set; }

    /// <summary>Việc 11: đã hiện dòng nhắc "xem YouTube: phụ đề lệch khung video?" chưa (chỉ hiện 1 lần).</summary>
    public bool BrowserHintShown { get; set; }

    /// <summary>Việc 11: vị trí phụ đề khách đã kéo, theo từng app (tên exe), tương đối với cửa sổ app.</summary>
    public Dictionary<string, Subio.Core.Display.RelativePlacement> Placements { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    private static string FilePath => Path.Combine(AppPaths.Root, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                if (s is not null)
                {
                    if (!VideoLanguage.All.Any(l => l.Code == s.Language)) s.Language = VideoLanguage.Auto;
                    // Model cũ không còn (ví dụ gemini-2.5-flash-lite bị Google đóng với khóa mới): về mặc định.
                    // Model lạ (ví dụ đã bị Google bỏ) thì về tự động.
                    if (s.TranslationModelChoice != AutoGeminiTranslator.Auto
                        && !KeyProviders.All.Any(p => p.PreferredModels.Contains(s.TranslationModelChoice)))
                        s.TranslationModelChoice = AutoGeminiTranslator.Auto;
                    if (s.KeyProviderChoice != KeyProviders.Auto && KeyProviders.Find(s.KeyProviderChoice) is null)
                        s.KeyProviderChoice = KeyProviders.Auto;
                    if (!Enum.IsDefined(s.SubtitleStyle)) s.SubtitleStyle = Subio.Core.Display.SubtitleLook.DefaultStyle;
                    if (!Enum.IsDefined(s.SubtitleColor)) s.SubtitleColor = Subio.Core.Display.SubtitleLook.DefaultColor;
                    if (s.LookVersion < Subio.Core.Display.SubtitleLook.LookVersion)
                    {
                        (s.SubtitleStyle, s.SubtitleColor) = Subio.Core.Display.SubtitleLook.MigrateLook(s.LookVersion, s.SubtitleStyle, s.SubtitleColor);
                        s.LookVersion = Subio.Core.Display.SubtitleLook.LookVersion;
                    }
                    return s;
                }
            }
        }
        catch (Exception)
        {
            // File hỏng: dùng mặc định.
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.Root);
            LookVersion = Subio.Core.Display.SubtitleLook.LookVersion;
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception)
        {
            // Không lưu được thì thôi, lần sau dùng mặc định.
        }
    }
}
