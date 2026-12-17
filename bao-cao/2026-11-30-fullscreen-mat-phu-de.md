# Subio — Sửa phụ đề biến mất khi video fullscreen (30/11/2026)

## Triệu chứng founder báo (bản 5d29124)

- Xem cửa sổ thường: phụ đề tiếng Việt hiện bình thường.
- Bấm fullscreen: **phụ đề biến mất hoàn toàn**, video vẫn phát.
- Thoát fullscreen: phụ đề hiện lại.

## Chẩn đoán (từ code + log thật)

- Log `loi-20261130.log` **không có** lỗi "phụ đề bị video che" → cửa sổ phụ đề
  vẫn nằm trên video theo kiểm tra z-order → không phải lỗi topmost/MPO.
- Vậy phụ đề hoặc bị **đặt sai tọa độ (rơi ra ngoài màn hình)** hoặc bị **ẩn**.

Hai điểm yếu tìm được trong `SubtitleWindow.xaml.cs`:

1. **Sai DPI khi quy đổi tọa độ.** `ToDipRects` dùng
   `CompositionTarget.TransformFromDevice` — tức DPI của **màn hình chứa cửa sổ
   phụ đề** — để quy đổi rect vật lý của **cửa sổ video**. Khi video fullscreen ở
   màn hình có DPI khác (hoặc DPI phụ đề chưa cập nhật sau chuyển màn hình),
   toạ độ bị lệch → phụ đề đặt ra ngoài vùng nhìn thấy → "biến mất". Thoát
   fullscreen thì toạ độ cửa sổ thường lại vừa → hiện lại. Khớp đúng triệu chứng.
   → Sửa: dùng `GetDpiForWindow(hwnd video)` — DPI của chính cửa sổ video.

2. **Nhận diện fullscreen quá chặt.** `_followFullscreen` chỉ bật khi
   `VideoFrameLayout.IsFullscreen` khớp ±2 DIP cả 4 cạnh. Fullscreen sát viền,
   còn taskbar, hoặc lệch vài px → cờ tắt → các cơ chế "đang fullscreen"
   (không auto-ẩn, giữ topmost, bố cục theo màn hình) không chạy.
   → Sửa: `_followFullscreen = AppWindows.CoversMonitor(...)` (sai số 8 px,
   điểm ảnh thật, không phụ thuộc DPI) **hoặc** `IsFullscreen` như cũ.
   Cờ này chỉ điều khiển hiển thị/auto-ẩn; bố cục vẫn do `VideoFrameLayout`
   quyết định nên không đổi hành vi cửa sổ thường.

## Đã sửa (commit `3f150af`, nhánh `devin/subio-translation-hardening`)

- `src/Subio.App/Interop/Win32.cs`: thêm P/Invoke `GetDpiForWindow`.
- `src/Subio.App/SubtitleWindow.xaml.cs`:
  - `ToDipRects` quy đổi theo DPI của cửa sổ video (fallback transform cũ khi
    `GetDpiForWindow` trả 0).
  - `ApplyFollow` bật `_followFullscreen` theo `CoversMonitor` ∪ `IsFullscreen`.

Không đổi giao diện, nút Tiếng Việt, nút X, bộ nhớ dịch, xuất SRT, hay logic
dịch/nhận dạng.

## Kiểm chứng

- `dotnet build -c Release`: **PASS** (0 lỗi, 0 cảnh báo).
- `dotnet test`: **297/297 PASS**.
- **NOT TESTED**: chưa chạy được fullscreen trên trình phát thật từ môi trường
  này — cần founder kiểm chứng lại bằng đúng trình phát đã báo lỗi. Nếu vẫn
  mất phụ đề, cần biết: trình phát nào (Chrome/YouTube, VLC, Media Player,
  mpv?), màn hình đơn hay nhiều màn hình, DPI/scale Windows bao nhiêu % —
  và có thể cần log chẩn đoán bổ sung.

## Ghi chú

- ZIP dùng thử mới: `artifacts/Subio-dungthu-20261130-3f150af.zip` (build từ
  commit `3f150af`). ZIP cũ `...-5d29124.zip` giữ nguyên.
