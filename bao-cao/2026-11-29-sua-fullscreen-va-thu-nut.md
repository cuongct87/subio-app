# Sửa lỗi fullscreen + thu gọn nút điều khiển (sau nghiệm thu a574521)

Ngày: 2026-11-29. Nhánh `devin/subio-translation-hardening`, tiếp tục PR #8.

## 1. Lỗi phụ đề bị che khi fullscreen

Nguyên nhân có thể và cách sửa (làm tất cả, vì không tái hiện được trên máy thật từng app):

- **Z-order không được khẳng định đủ mạnh**: trước chỉ có `Topmost=true` + `SetWindowPos(HWND_TOPMOST)` trên DispatcherTimer 400 ms — nếu luồng UI nghẽn (đang phiên ASR+dịch) hoặc player tự kéo cửa sổ lên trên, phụ đề bị che. Nay:
  - `SubtitleWindow` và `SubtitleToolbar` mỗi cái có **timer nền riêng 300 ms** gọi `SetWindowPos(HWND_TOPMOST, SWP_NOACTIVATE)` — không phụ thuộc Dispatcher, không cướp focus.
  - `ApplyFollow` vẫn giữ nhịp dự phòng 400 ms.
  - **`VerifyAboveVideo`**: mỗi nhịp đọc z-order THẬT (`GetTopWindow`/`GW_HWNDNEXT` qua `AppWindows.IsAbove`) so phụ đề với HWND video; bị đẩy xuống thì kéo lên ngay, vẫn không được thì ghi `loi-*.log` (tối đa 1 lần/30 s) để chẩn đoán.
  - `Win32.KeepTopmost` trả `bool` (kết quả `SetWindowPos`) thay vì `void`.
- **Bám HWND cũ**: trước chỉ `Describe(hwnd)` → null mới `FindMain`. Nay `VideoWindowTracker` (file mới, `src/Subio.App/VideoWindowTracker.cs`):
  - Cửa sổ đang bám bị đóng/ẩn → tìm lại ngay.
  - Cứ ~2 giây `FindMain` lại; **chuyển HWND khi cửa sổ mới phủ kín màn hình còn cửa sổ cũ không** (dấu hiệu app mở bề mặt fullscreen riêng). Không đổi khi cả hai đều thường → không nhảy cửa sổ.
  - `AppWindows.FindMain` sửa: trước bỏ mọi cửa sổ owned và cửa sổ không tiêu đề — một số player mở fullscreen bằng cửa sổ owned/không tiêu đề nên bị bỏ sót. Nay chấp nhận các trường hợp đó **chỉ khi phủ kín màn hình** (`CoversMonitor`, sai số 8 px).
- Thêm `AppWindows.IsVisible`, `AppWindows.CoversMonitor`, `AppWindows.IsAbove`.

## 2. Thu gọn nút điều khiển

- Bỏ nút "Mở Subio" khỏi overlay (mở app vẫn qua menu/biểu tượng khay hệ thống như cũ — `MainWindow.Auto.cs` không đổi).
- Chỉ còn 1 nút đổi kiểu phụ đề; chữ hiển thị `SubtitleModes.DisplayName` → "Tiếng Việt" / "Tiếng gốc" / "Song ngữ" (bỏ tiền tố "Phụ đề:").
- Nhỏ hơn: FontSize 12→11, Padding `8,2`→`8,1`, Margin về 0 (đo thật ~133×38 DIP).
- Vị trí: `SubtitleLayout.CornerButtonPosition` — góc dưới-phải **vùng làm việc**, cách mép 10 px (`CornerButtonMargin`, trong khoảng 8–12 yêu cầu). Độc lập khung phụ đề; timer 700 ms tự đặt lại khi đổi màn hình/fullscreen/kích thước.
- Nút có timer topmost riêng 300 ms (chung lỗi fullscreen với khung phụ đề).
- Bấm đổi chế độ giữ nguyên (`ModeClicked` → `SetMode(Next)`); không thêm nút/khung nào khác.

## 3. Kiểm thử

- `dotnet build -c Release`: 0 lỗi / 0 cảnh báo.
- `dotnet test -c Release`: **289/289 PASS** (2 test toolbar cũ viết lại theo `CornerButtonPosition`).
- **Fullscreen thực tế** (máy này, Windows 11, màn hình 1920×1080): harness WPF ngoài repo chạy `SubtitleWindow` + `SubtitleToolbar` + `VideoWindowTracker` THẬT của app chống lại cửa sổ "video" borderless-topmost phủ kín màn hình, tự `SetWindowPos(HWND_TOPMOST)` mỗi 1 giây:
  - Tracker bám đúng HWND video (`cover=True 1920x1080`).
  - Z-order mẫu 6 lần: phụ đề trên video **6/6**, nút **6/6** — không bị che dù video liên tục kéo lên.
  - Vị trí nút khớp công thức góc dưới-phải (sai số 0.0 DIP).
  - Đóng cửa sổ video, mở **cửa sổ fullscreen MỚI** (HWND khác, owned, không tiêu đề): tracker tự chuyển đúng trong ~2–4 giây, z-order lại 4/4.
  - Video về cửa sổ thường: phụ đề vẫn trên, tracker giữ đúng HWND.
  - Chụp màn hình xác nhận bằng pixel: chữ phụ đề trắng hiện trên nền video, nút tối + chữ trắng ở góc.
- **Chưa kiểm chứng**: chưa chạy WMP/Chrome/Edge/VLC thật (cần founder mở video); cơ chế fullscreen borderless-topmost đã kiểm nhưng exclusive fullscreen thật (nếu app dùng) không overlay nào vượt được — trường hợp đó hiếm trên Win10/11.

## 4. Vòng 2 — chỉnh lại nút (theo góp ý founder trên 5e985dc)

- Nút đo thật trước chỉnh: **133×38 DIP** — quá lớn. Nguyên nhân phụ: `SizeToContent` trên cửa sổ `AllowsTransparency` tự phóng to ~2,3 lần nội dung (probe: nút DesiredSize 56×15 nhưng cửa sổ ra 133×38). Sửa bằng cách **bỏ SizeToContent, tự đo `DesiredSize` của nút rồi đặt Width/Height tay** (`FitToContent`, gọi khi khởi tạo / đổi chế độ / đổi DPI).
- Sau chỉnh (font 11, padding `8,3`): nút đo thật **67×23 DIP** ≈ mục tiêu ~70×24.
- Chữ chỉ còn "Tiếng Việt" / "Tiếng gốc" / "Song ngữ".
- Vị trí: `SubtitleWindow.ButtonCornerBounds` — **fullscreen → toàn bộ monitor bounds** (nút sát đáy màn hình thật, trước dùng WorkArea nên nằm cao hơn ~48 DIP); **không fullscreen → vùng làm việc** (không đè taskbar). Cách mép 5 px (`CornerButtonMargin = 5`). Độc lập khung phụ đề.
- Kiểm thử lại harness fullscreen thật: fullscreen Left/Top khớp công thức 5 px từ đáy-phải màn hình; windowed khớp 5 px từ đáy-phải vùng làm việc; z-order 6/6 + 4/4; nút vẫn đổi chế độ.

## 5. Đóng gói

- ZIP mới `artifacts/Subio-dungthu-20261129-<commit>.zip` qua `tools/dong-goi.ps1`; ZIP cũ giữ nguyên.
- Không merge; chờ founder nghiệm thu.
