# Việc 17 · Phụ đề mặc định: chữ vàng viền đen (founder Duyệt 12/12/2026 14:21)

**Người làm:** Gemini (Antigravity), trên laptop founder.
**Nền:** `main` sau khi gộp PR #11 (commit `0f3c671`, Việc 16).
**Nhánh:** `gemini/subio-17-mac-dinh-chu-vang`. Mở Pull Request vào `main`, **không tự gộp**.

## Vì sao

Founder thử bản Việc 16 ngày 12/12/2026:
- Mặc định hiện tại là **Kiểu chữ "Chữ trơn" + Màu "Tự động"**: app tự đổi chữ trắng ↔ tối theo nền, nên chữ **nhảy màu**, nhiều khi nhìn không rõ.
- Founder đã chỉnh tay sang **"Chữ viền đen" + "Vàng"** và thấy **đọc rõ** trên cả nền sáng lẫn nền tối.
- Founder **không muốn "Nền mờ"** (trước đây đã thử, thấy khó chịu). Không dùng nền mờ làm mặc định.

## Việc cần làm

1. Trong `src/Subio.App/AppSettings.cs`, đổi mặc định:
   - `SubtitleStyle` = `Outline` (Chữ viền đen)
   - `SubtitleColor` = `Yellow` (Vàng)
   - Cỡ chữ **giữ nguyên** như hiện tại.
2. **Người dùng cũ:** tăng `SubtitleLook.LookVersion` và viết bước chuyển đổi: máy nào **vẫn đang để đúng mặc định cũ** (Chữ trơn + Tự động) thì chuyển sang Chữ viền đen + Vàng. Máy nào người dùng **đã tự chọn kiểu khác thì giữ nguyên**.
3. Nếu viền đen hiện tại quá mỏng khi chữ vàng nằm trên nền sáng (trắng, hồng, bầu trời), làm viền **dày hơn một chút**. Ghi rõ đã đổi độ dày bao nhiêu. Không thêm nền mờ.
4. Sửa ghi chú/tooltip trong `MainWindow.xaml` cho đúng mặc định mới.
5. Cập nhật hoặc thêm bài kiểm tra cho mặc định mới và bước chuyển đổi. Chạy `dotnet test` toàn bộ.
6. Build bản Windows tự chạy (win-x64 self-contained) vào thư mục mới trên Desktop, **không ghi đè** bản Việc 16 hay bản 30/11.

## Bắt buộc

- Chỉ đổi phần hiển thị phụ đề. Không đụng nghe, dịch, hàng đợi, VAD, cổng tiếng Việt, tua video.
- Không thêm dịch vụ trả phí, không đưa khóa vào repo.
- Đầu mô tả PR ghi tên model, tách rõ đã chạy thử thật và chưa kiểm. Báo cáo ngắn vào `bao-cao/2026-12-xx-viec-17.md`.

## Ghi chú (không làm trong việc này)

Toàn màn hình bằng **Media Player** của Windows vẫn che phụ đề, do Windows đặt app này lên lớp riêng. Founder chấp nhận dùng **VLC hoặc PotPlayer** khi xem toàn màn hình. Hướng "ký số + cài như phần mềm trợ năng (UIAccess)" để sau, chỉ làm khi founder duyệt riêng.
