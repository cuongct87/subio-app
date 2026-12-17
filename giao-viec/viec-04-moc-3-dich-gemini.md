# Giao việc cho Kiro – Subio, Mốc 3: dịch sang tiếng Việt + chế độ chính xác cao bằng Gemini

- **Founder duyệt hướng đi:** 20/11/2026. **Chỉ bắt đầu khi founder đã gộp Pull Request của việc 03.**
- **Nhánh:** `poc/moc-3` từ `main`. Đọc `YEU-CAU-FOUNDER.md` trước.

## Khóa API (bắt buộc)
- Người dùng tự nhập khóa Gemini (BYOK). Lưu **mã hóa** bằng Windows DPAPI, không bao giờ ghi ra log, không đưa lên Git.
- Lúc thử, founder tự dán khóa của mình vào app. Kiro **không** tạo khóa, không bật dịch vụ trả phí mới.
- **Trần chi phí khi thử:** tổng âm thanh gửi lên Gemini trong cả Mốc 3 không quá **60 phút**; ghi số token / ước tính tiền từng phép thử.
- Tên model và giá: **tra trang chính thức của Google** lúc làm, ghi link vào báo cáo. Chọn model rẻ nhất đủ dùng.

## Làm
1. **Dịch:** chữ chính thức (sau khi chốt đoạn) gửi Gemini dịch sang tiếng Việt, kèm 2–3 câu trước làm ngữ cảnh. Đo trễ thêm của bước dịch.
2. **Đổi kiểu phụ đề ngay khi đang nghe** (yêu cầu founder): Chỉ tiếng Việt / Chỉ tiếng gốc / Song ngữ (gốc trên, Việt dưới). Nút nhỏ trên thanh phụ đề + phím tắt.
3. **Ghi nhớ phụ đề:** lưu cả bản gốc lẫn bản dịch theo video, xem lại không gọi API (đặc tả mục 10).
4. **Phép thử "chính xác cao" cho Nhật / Hàn:** gửi thẳng âm thanh từng đoạn lên Gemini để **vừa nghe vừa dịch trong một lần gọi**. Đo trên bộ thử: trễ, chi phí ước tính cho 1 giờ, và so chữ Gemini nghe được với Whisper base (cho 5 câu mẫu mỗi ngôn ngữ vào báo cáo để founder / người biết tiếng đánh giá).
5. Báo cáo `bao-cao/YYYY-MM-DD-moc-3.md`, mở Pull Request, không gộp. Dừng.

## Luật như cũ
Mỗi bước một commit; kẹt 2 lần thì dừng; mỗi phép đo tối đa 5 phút; không để tiến trình chạy ngầm khi kết thúc.
