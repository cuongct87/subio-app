# Subio — P0 theo BAO-CAO-ASR-DICH-SUBIO-v1 (30/11/2026, đợt 2)

Founder đã cung cấp báo cáo kỹ thuật (FLEURS ja_jp + nhiễu, CPU int8) và duyệt:
NLLB chỉ dùng thử cá nhân phi thương mại (không đóng gói bán, chưa đổi model),
tách nhánh gain VAD/ASR có benchmark, watchdog phát hiện treo không exception,
giai đoạn 2–3 chia commit để rollback. Không viết lại app, không đổi giao diện,
không merge.

## Đã làm trong commit này

### P0-1. VAD theo số đo (§5.1/§13) — `PipelineOptions.Recommended`
- StartThreshold 0,5 → **0,25**; EndThreshold 0,35 → **0,175** (giữ tỉ lệ hysteresis 0,7).
- MinSilenceMs 500 → **200**; PadMs 200 → **250**; MinSpeechMs 150 → **100**.
- MaxSpeechMs giữ 6000 (< 15 s đề xuất), CutAtSoftestPause giữ — đã cắt ở chỗ
  ngắt nhỏ nhất, tương đương split rule của báo cáo ở mức 6 s.
- Lý do số: ngưỡng 0,5 làm mất 14,2 điểm CER ở điều kiện khó; 0,25 chỉ còn 3,24.

### P0-4. Tách nhánh gain (§7) — `SpeechSegmenterOptions.AsrBypassGain` (mặc định TẮT)
- VAD luôn nghe bản đã khuếch đại; khi cờ bật, audio lưu cho ASR là bản GỐC.
- Cờ `--asrraw` đã nối vào `Subio.Probe bench` để đo 2 phương án:
  `bench <tên> sense-app cpu 200 1000 -6000 en --agc` vs thêm `--asrraw`.
- **Chưa đổi mặc định** — chờ số CER trên audio thật (cần ja.wav; en.wav có sẵn
  chạy được ngay: `dotnet run --project tools/Subio.Probe -c Release -- bench …`).

### P0-7 (một phần). Watchdog treo-không-exception (§11.7)
- `TranscriptionPipeline`: theo dõi chunk âm thanh cuối; >1,5 s không có mẫu →
  re-arm nguồn qua `IAudioSourceRearm.Rearm()` (mới) + bắn `AudioStalled`.
- `ProcessLoopbackCapture.Rearm()`: dừng luồng bắt **im lặng** (không bắn
  `Stopped` → kênh pipeline không đóng) rồi `Start()` lại.
- Nguồn không hỗ trợ re-arm → chỉ báo sự kiện, KHÔNG Stop/Start (tránh đóng
  kênh vĩnh viễn).
- Khoảng lặng tự nhiên KHÔNG kích watchdog: capture vốn tự chèn mẫu im lặng
  khi app ngừng phát → chunk vẫn chảy.
- `MainWindow` nghe `AudioStalled`: ghi `loi-*.log` [audio treo] + `joiner.Discard()`
  (âm thanh hai phía chỗ treo không liền mạch).

## Chưa làm trong đợt này (ghi rõ để không mất)

- **P0-2 merge rule <300 ms**: cần giữ bản dịch của câu trước tới khi biết câu
  sau — thiết kế: giữ `_mergeHeld` + neo đồng hồ âm thanh, flush theo timeout
  ~400 ms hoặc khi final sau tới (quyết bằng AudioStart/End chính xác). Chưa
  code — phức tạp, sẽ làm commit riêng.
- **P0-5 seek reset**: đã có Discard joiner + retry; chưa reset VAD state /
  burst counter của rate limiter (cần API mới trên TranslationRateLimiter).
- **P0-6 rebind theo phiên audio active + EVENT_SYSTEM_FOREGROUND**: chưa làm —
  đụng `AudioSessionLister`/auto-follow, cần đọc thêm.
- **P1**: NLLB local (founder: chỉ thử cá nhân, chưa đóng gói), tầng 2 turbo,
  budget governor, SQLite cache + fingerprint + SMTC — chưa làm.
- **P2**: speaker diarization ECAPA, de-reverb, GPU path — chưa làm.
- Mục 5.4 (log cue_in/cue_out tầng hiển thị): chưa làm — đã có [chan-doan-phu-de].

## Kiểm chứng

- `dotnet build` Release: PASS. `dotnet test`: **297/297 PASS**.
- Watchdog/rearm/VAD-config chưa chạy thử trên máy thật — NOT TESTED.
- Rollback: mỗi mục một commit riêng trên nhánh.

## Cần founder

1. Test fullscreen với ZIP mới → đọc `loi-*.log` (tôi sẽ tự đọc log trên máy
   sau khi founder báo đã thử, theo chỉ đạo).
2. Quyền truy cập repo `cuongct87/ai-council` để cập nhật hồ sơ cho Claude —
   chưa clone được trên máy này.
3. `ja.wav` testset trên phim Nhật thật để chạy `vadbench`/`bench --asrraw`.
