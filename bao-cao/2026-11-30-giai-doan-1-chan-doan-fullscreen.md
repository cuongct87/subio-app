# Subio — Giai đoạn 1: chẩn đoán fullscreen + benchmark VAD (30/11/2026)

Đối chiếu PR #8 (nhánh `devin/subio-translation-hardening`). Lưu ý: file
`BAO-CAO-ASR-DICH-SUBIO-v1.txt` **không có trong workspace** (đã tìm repo,
Downloads, Desktop) — làm theo mô tả trong giao việc; nếu file có thêm ràng
buộc riêng cần bổ sung thì báo lại.

## Giai đoạn 1 — đã làm

### 1. Fullscreen: chẩn đoán runtime thay vì đoán

- `ErrorLog.WriteInfo` (mới, `src/Subio.Core/Diagnostics/UserErrors.cs`):
  ghi dòng chẩn đoán thường vào `loi-*.log` — không phải exception.
- `SubtitleWindow.MaybeLogFollowDiag`: mỗi khi trạng thái bám cửa sổ đổi
  (fullscreen / ẩn / muốn hiện / đang hiện / vị trí) và lặp lại **mỗi 15 s
  trong lúc fullscreen**, ghi vào log: hwnd, rect vật lý + DIP của cửa sổ
  video và màn hình, DPI (`GetDpiForWindow`), `covers`, `full2px`, `an`
  (Place.Hidden), `muonHien`, `hienThi`, vị trí + kích thước phụ đề, và
  `trenVideo` (IsAbove thật trong z-order).
- Giữ nguyên 2 sửa đoán-DPI hôm trước (`3f150af`): quy đổi tọa độ theo
  `GetDpiForWindow` của cửa sổ video + nhận diện fullscreen theo
  `CoversMonitor`. Log mới sẽ cho biết chính xác nhánh nào sai nếu còn lỗi.
- **Cần founder kiểm thử lại** trên đúng trình phát đã báo lỗi, rồi gửi
  `loi-YYYYMMDD.log` — dòng `[chan-doan-phu-de]` sẽ nói phụ đề bị ẩn
  (`an=true`/`hienThi=false`), đặt sai chỗ (`phuDe=` ngoài màn hình), hay
  bị che (`trenVideo=false`).

### 2. Benchmark VAD — script + kết quả thô

- Lệnh mới: `Subio.Probe vadbench [file.wav]` (`tools/Subio.Probe/VadBench.cs`).
  Chạy SileroVad + SpeechSegmenter trên file wav bất kỳ (tự resample 16 kHz),
  in số đoạn, tổng ms tiếng, đoạn <300 ms / <1 s, trung vị, p90, mốc thời
  gian. Mặc định `%LOCALAPPDATA%\Subio\testset\en.wav`.
- Kết quả thô trên `en.wav` (17,6 s, audio thật đã ghi từ Chrome):

  | cấu hình | số đoạn | ms tiếng | đoạn <300ms | <1s | median | p90 |
  |---|---|---|---|---|---|---|
  | hien-tai (0.5/0.35, im 500, pad 200, min 150) | 4 | 14080 | 0 | 0 | 3296 | 5952 |
  | de-xuat (0.25/0.175, im 200, pad 250, min 100) | 5 | 13632 | 0 | 0 | 3232 | 3520 |
  | de-xuat tắt AGC | 5 | 13088 | 0 | 0 | 3104 | 3552 |

- Nhận xét: cấu hình đề xuất tách mịn hơn (5 đoạn thay 4, p90 giảm
  5952→3520 ms → phụ đề chốt sớm hơn), không sinh đoạn vụn <300 ms trên
  clip này. **Chưa đổi mặc định** — mới chỉ có 17,6 s tiếng Anh, chưa đủ
  bằng chứng cho thoại Nhật thì thầm/nhạc nền. Cần founder ghi thêm file
  `ja.wav` bằng `Subio.Probe testset` trên phim Nhật thật rồi chạy lại
  `vadbench` trước khi chốt ngưỡng.

### 3. Tách nhánh tăng âm VAD / ASR — đã kiểm tra, không cần sửa

- `SpeechSegmenter.ProcessFrame`: `InputLevelNormalizer.ScaleFrame` nhân độ
  lợi vào khung **trước** `vad.Predict`, và chính khung đã khuếch đại đó được
  lưu vào đoạn → **cả VAD lẫn ASR nghe cùng một bản đã tăng** — đúng mục
  tiêu (lời nhỏ được cả hai cùng hưởng).
- Độ lợi chỉ học từ khung VAD nghi là tiếng nói (`Observe(inputRms, p)`),
  nhả về 1 trên nhạc/im lặng (~1,6 s release). Rủi ro còn lại: nhạc ngay sau
  thoại được khuếch đại đuôi ~1,6 s — đã có `HallucinationFilter` lọc chữ
  bịa; chưa thấy phụ đề giả trong log.

### 4. Watchdog / phục hồi — đã kiểm tra, đúng yêu cầu

- `OnPipelineFaulted` chỉ chạy khi pipeline ném exception thật (tối đa 2
  lần tự thử ở chế độ tự động). Khoảng lặng tự nhiên KHÔNG reset pipeline —
  `_silenceTimer` chỉ xóa chữ cũ sau 15 s.
- Tua phim: `FragmentJoiner.Discard` khi hai câu chốt cách >10 s; đổi video:
  bộ nhớ theo tiêu đề cửa sổ thật. Không xóa bộ nhớ, không reset quota.

## Giai đoạn 2 — khảo sát, CHƯA tích hợp

- "Hiện nhanh nhất, không đợi đủ 3 câu": `FragmentJoiner` đã đúng — chỉ giữ
  mẩu cụt (Nhật: <4 ký tự CJK), ghép tối đa 3 mẩu, tự xả sau 2,5 s. Không
  cần sửa.
- "Câu chậm không đè lời mới": đã đúng — bản dịch gắn theo `SegmentIndex`,
  bảng chỉ hiện 2 câu gần nhất; câu cũ về muộn không ghi đè câu mới, vẫn
  lưu vào bộ nhớ.
- **NLLB local JA–VI: vấn đề bản quyền** — NLLB-200 là **CC-BY-NC-4.0**
  (cấm thương mại), không được đóng vào app bán. Phương án thay thế cần
  founder chọn: (a) giữ Gemini BYOK như hiện tại, (b) nghiên cứu model
  JA→VI giấy phép thương mại được (ví dụ MADLAD-400 — cần kiểm tra kỹ
  giấy phép từng cặp ngôn ngữ), (c) dịch đôi JA→EN→VI qua model nhẹ.
- Whisper turbo kiểm chứng câu khó: có `bench` sẵn trong Subio.Probe,
  cần audio JA thật để đo — chưa chạy được.

## Giai đoạn 3 — chưa làm (cần nhiều phiên)

Nhận diện video + thời gian phát thực, SMTC, audio fingerprint, xem lại/
lần 2, giữ lịch sử — khối lượng lớn, sẽ tách việc riêng khi founder duyệt
phạm vi (mục 3 của giao việc gốc `viec-13` mới chỉ làm "đi theo kịch bản").

## Kiểm chứng

- `dotnet build` Release: PASS. `dotnet test`: **297/297 PASS**.
- `vadbench` đã chạy thật trên `en.wav` (kết quả trên).
- **NOT TESTED**: fullscreen trên trình phát thật (chờ log chẩn đoán mới),
  VAD trên thoại Nhật thật, mọi mục Giai đoạn 2–3.

## Rollback

Mỗi giai đoạn một commit riêng trên nhánh; revert commit là về trạng thái
cũ. Không đổi giao diện, không merge.
