# Báo cáo sửa 7 lỗi nghiệm thu trên phim thật — 30/11/2026

Commit: `e7fbaa3` trên nhánh `devin/subio-translation-hardening` (PR #8).
Build: `dotnet build` Release OK, `dotnet test` **297/297 PASS**.

## Đã sửa trong mã nguồn

| # | Lỗi founder báo | Sửa gì | Trạng thái kiểm chứng |
|---|---|---|---|
| 1 | Dịch không ổn định, lúc dịch lúc không | `TranslationQueue` giờ **thử lại tối đa 3 lần** khi lỗi tạm (mất mạng, timeout 20 s, máy chủ 5xx, 429 theo phút, shop trả lỗi auth tạm) — trước đây mỗi lỗi là mất câu vĩnh viễn. Log thật `latency-20261129-222037` có **13 câu "loi"** và trễ `hien` 8–18 s, p95 dịch 25 s. Lỗi khóa/4xx/quota ngày vẫn báo ngay, không retry. | **NOT TESTED trên phim thật** — cần founder xem lại. Cơ chế retry có unit-test gián tiếp qua build; chưa có test tự động cho nhánh retry. |
| 1b | Chế độ Tiếng Việt tự hiện tiếng Nhật | `SubtitleBoard.Compose`: câu dịch lỗi/chưa có bản dịch giờ hiện "…" nhạt thay vì chữ gốc. Test cũ được cập nhật theo yêu cầu mới (`Vietnamese_FailedTranslation_ShowsWaiting_NotOriginal`). | PASS (unit test). |
| 1c | Offline không tự phục hồi | `LocalTranslator._broken` (hỏng vĩnh viễn) → **cooldown 30 s rồi tự thử lại**: `Broken` chỉ đúng trong 30 s sau lỗi, `IsAvailable` mở lại, `EnsureStarted` dựng lại process python. Chế độ chỉ-dịch-trên-máy sống lại sau lỗi tạm mà không cần mở lại app. | **NOT TESTED** — cần model local cài sẵn để thử rút điện giữa chừng. |
| 2 | Giọng nhỏ/thì thầm không nhận dạng | `InputLevelNormalizer`: `ProbMin` 0.2→0.15, `MinInputRms` 0.0008→0.0005, `MaxGain` 8→12 (~21,6 dB). `SpeechSegmenter.MinThresholdFactor` 0.75→0.7 (cảnh yên tĩnh ngưỡng VAD thấp hơn ~7%). Vẫn chỉ khuếch đại khung VAD nghi là tiếng nói, nhạc nền VAD thấp vẫn không bị đẩy lên — không tăng âm lượng phim, không sinh phụ đề từ nhạc (HallucinationFilter + MinSpeechMs giữ nguyên). | **NOT TESTED với thoại thật** — test AutoGain (mô phỏng VAD) PASS, nhưng không thay được nghe thử phim. |
| 3 | Tua phim → phụ đề ngừng dịch một lúc | Nguyên nhân chính: hàng đợi dịch/ASR đầy câu trước khi tua, câu mới xếp sau. Đã sửa phần kiểm soát được: (a) `FragmentJoiner.Discard()` — khoảng lặng >10 s giữa hai câu chốt (dấu hiệu tua) thì **bỏ mẩu câu cũ đang giữ**, không ghép lẫn nội dung hai vị trí; (b) retry lỗi tạm giúp hàng đợi thông nhanh hơn. Phần tồn đọng: không có cách nào phát hiện chính xác thao tác tua từ audio loopback — câu đã vào hàng trước khi tua vẫn được xử lý (tự rơi sau ≤15 s theo `MaxWaitMs`). | **NOT TESTED** — cần tua thật trên phim. |
| 4 | Đổi video → không dịch nữa | `VideoTitle` trước chỉ đọc `Process.MainWindowTitle` — **Media Player trả rỗng** nên mọi video dùng chung một bộ nhớ `Microsoft.Media.Player-<hash>` và không bao giờ phát hiện đổi video. Giờ ưu tiên **tiêu đề của đúng HWND cửa sổ phụ đề đang bám** (`AppWindows.Title`), fallback `MainWindowTitle`, rồi `FindMain`. Áp cho cả đổi video trong cùng cửa sổ lẫn cùng tab trình duyệt. | **NOT TESTED** — cần đổi video thật trong Media Player/Chrome. |
| 5 | Fullscreen không thấy phụ đề | Log `loi-*.log` **không có** lỗi "phu de bi video che" → z-order/topmost không phải nguyên nhân chính. Nguyên nhân khả dĩ nhất: auto-hide — im tiếng >10 s (cảnh nhạc / thoại nhỏ VAD sót) → `AutoFollower` ra lệnh ẩn phụ đề, kể cả đang fullscreen. Sửa: **`HideSubtitle` bị bỏ qua khi cửa sổ video đang phủ kín màn hình** (`FollowingFullscreen`), + khẳng định lại thuộc tính `Topmost` mỗi nhịp follow. Giới hạn còn lại: fullscreen "exclusive"/MPO của một số player không cho phép cửa sổ nào nổi lên — nếu founder vẫn không thấy sau bản này, cần biết tên player để kiểm tra chế độ render. | **NOT TESTED trên fullscreen thật** — logic z-order đã đúng trong log, nhưng chưa chạy lại trên máy founder. |
| 6 | Nghiên cứu chất lượng dịch | Xem mục riêng bên dưới. | Nghiên cứu xong, **không tích hợp corpus** (lý do license). |

## Mục 6 — nghiên cứu kho câu song ngữ (tóm tắt)

Đã đọc `giao-viec/viec-12-dich-nhap-tren-may.md` + `bao-cao/2026-11-21-dich-tren-may.md` và khảo sát OPUS/OpenSubtitles/Tatoeba/từ điển JA–VI:

- **OpenSubtitles** (lớn nhất, đúng domain phim nhất): **không có giấy phép thương mại rõ ràng** — opensubtitles.org ghi "Commercial use prohibited", phụ đề là tác phẩm có bản quyền. → **Loại**.
- **JaViCorpus**: tác giả ghi rõ "research purposes only, no commercial usage". → **Loại**.
- **TED**: CC BY-NC-ND / TED Usage Policy — không thương mại. → **Loại**.
- **Tatoeba**: CC BY 2.0 — dùng thương mại được nhưng **bắt buộc attribution từng câu**; ja–vi chỉ ~vài nghìn câu, văn phong học đường, ít slang phim. **Quá ít để làm MT local.**
- **WikiMatrix**: CC BY-SA 4.0 — share-alike rủi ro cho app thương mại.
- **Từ điển JA–VI** (`bunchaway/tu-dien-nhat-viet` CC BY-SA 4.0): có thể làm glossary thuật ngữ, nhưng share-alike cần cân nhắc.
- **Model MT local JA→VI** (`opus-mt-ja-vi`): huấn luyện trên OpenSubtitles → cùng vấn đề license; chất lượng BLEU ~20, kém xa Gemini — không nên mở rộng ngoài NLLB hiện có.

**Kết luận mục 6: KHÔNG tích hợp corpus** — không có nguồn ja–vi lớn nào license sạch cho app thương mại, và corpus sạch (Tatoeba+WikiMatrix) quá ít câu để cải thiện chất lượng thật. Hướng cải thiện chất lượng khả thi nhất (đề xuất, chưa làm vì ngoài phạm vi sửa lỗi): **gửi thêm ngữ cảnh 2–3 câu trước/sau cho Gemini** thay vì dịch câu rời — đã có `ContextSize=3` câu trước trong `TranslationQueue`, có thể mở rộng thành cửa sổ hội thoại hai phía. Cần founder duyệt trước khi đổi prompt.

## Những gì founder cần kiểm tra lại trên phim thật

1. Xem phim ≥30 phút, thử: tua tiến/lùi, đổi video (cùng cửa sổ + cùng tab), bật/tắt Wi-Fi, fullscreen nhiều lần.
2. Câu thoại nhỏ/thì thầm — so với bản trước.
3. Chế độ Tiếng Việt: không còn hiện tiếng Nhật thay bản dịch.
4. Nếu dùng **dịch trên máy (offline)**: rút server/model giữa chừng → sau ~30 s phải tự dịch lại được.
5. Nếu fullscreen vẫn không thấy phụ đề: **cho biết tên player + cách vào fullscreen** (F11 / nút player / phím F của mpv) — có thể là MPO/exclusive fullscreen không khắc phục được bằng overlay thường.

## Giới hạn trung thực

- Chưa xem phim thật 30 phút — mọi khẳng định "đã sửa" ở trên là **sửa theo phân tích code + log**, chưa phải kiểm chứng end-to-end.
- Không tích hợp corpus dịch (mục 6) — báo cáo nghiên cứu đầy đủ ở trên.
- Không đổi giao diện, nút "Tiếng Việt", nút X, bộ nhớ dịch, xuất SRT — các phần đó giữ nguyên.

## File đã đổi

`TranslationQueue.cs` (retry), `LocalTranslator.cs` (tự phục hồi), `InputLevelNormalizer.cs` + `SpeechSegmenter.cs` (nhạy hơn với giọng nhỏ), `SubtitleBoard.cs` (không hiện tiếng Nhật thay dịch), `FragmentJoiner.cs` (`Discard`), `MainWindow.xaml.cs` + `MainWindow.Auto.cs` (tua phim, đổi video, fullscreen), `SubtitleWindow.xaml.cs` (Topmost + expose trạng thái), 2 file test cập nhật.
