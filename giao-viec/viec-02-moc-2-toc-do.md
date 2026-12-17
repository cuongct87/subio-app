# Giao việc cho Kiro – Subio, Mốc 2: tăng tốc và tăng độ chính xác (đo rồi mới chọn)

- **Founder duyệt:** 20/11/2026. **Làm sau khi xong Task 11 của Mốc 1.**
- **Nhánh:** tạo `poc/moc-2` từ `poc/moc-1`. Không đẩy vào main, không tự gộp.
- **Mục tiêu founder:** chữ hiện chậm hơn tiếng **0,5–1 giây**; ít lỗi hơn (ví dụ sai trợ từ tiếng Hàn 의/에), vì người dùng chính là người học tiếng.
- **Không tốn tiền:** mọi thứ chạy trên máy. Không gọi API, không làm phần dịch ở mốc này.

## Bước 1 – Bộ thử cố định (để so sánh công bằng)
- Dùng `Subio.Probe capture` ghi 4 file, mỗi file khoảng 60 giây: Anh, Nhật, Hàn, Trung (lấy từ video YouTube có người nói rõ).
- Lưu ở `%LOCALAPPDATA%\Subio\testset\`, **không đưa lên Git** (tiếng của video người khác).
- Bản chữ chuẩn để chấm: chạy model **large-v3-turbo** trên 4 file (chậm cũng được, chỉ làm 1 lần), lưu thành file đáp án.
- Thước đo độ chính xác: **CER** (tỷ lệ ký tự sai so với đáp án). Ghi rõ đây là đáp án do model mạnh tạo ra, không phải người làm.

## Bước 2 – Thử từng cách, đo trên laptop founder
| Mã | Thử gì |
| --- | --- |
| A | Hiện trạng Mốc 1 (base, CPU, chờ im lặng 0,5 s) — làm mốc so sánh |
| B | Chờ im lặng 0,3 s (kiểm câu không bị cắt vụn) |
| C | Chạy bằng card đồ họa: `Whisper.net.Runtime.Vulkan` (kiểm giấy phép MIT). Tự quay về CPU nếu máy không có / lỗi |
| D | Model **small**, và nếu C nhanh thì thêm **large-v3-turbo** (có SHA-256 như Mốc 1) |
| E | **Chữ hiện dần:** trong lúc người đang nói, cứ 0,5–1 s chạy Whisper trên đoạn đang dở, hiện chữ tạm (màu nhạt), khi chốt đoạn thì thay bằng chữ chính thức |

## Bước 3 – Báo cáo bảng so sánh
Ghi vào `bao-cao/2026-11-20-moc-2.md`, mỗi cấu hình một dòng:
**trễ tới chữ đầu tiên**, **trễ tới câu hoàn chỉnh**, **CER từng ngôn ngữ**, % CPU / GPU, dung lượng model.
Kèm đề xuất: cấu hình mặc định, và cách **tự chọn model theo sức máy** (máy mạnh model lớn, máy yếu model nhỏ — đúng đặc tả).

## Luật
- Mỗi thử nghiệm một commit, push lên `poc/moc-2`.
- Kẹt cùng một lỗi quá 2 lần thì dừng, báo cáo.
- Thêm 1 phép thử nhanh: **đeo tai nghe** (có dây hoặc Bluetooth) — phụ đề vẫn chạy (xem `YEU-CAU-FOUNDER.md`).
- **Dừng sau Bước 3** để founder chọn. Chưa sửa app theo cấu hình mới khi founder chưa chọn.
