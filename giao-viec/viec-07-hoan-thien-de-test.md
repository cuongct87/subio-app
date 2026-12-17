# Giao việc cho Kiro – Subio: hoàn thiện để founder test thật (20/11/2026, founder duyệt)

Nhánh `poc/hoan-thien` từ `main`. Founder sẽ test bằng khóa miễn phí, sau đó mới nạp tiền để dùng bản trả phí.
Đọc `YEU-CAU-FOUNDER.md` và `bao-cao/2026-11-20-dich-nhanh.md` (nhánh `poc/dich-nhanh`) trước.

## Làm
1. **Dán khóa là chạy** (yêu cầu founder): màn hình chính chỉ còn 1 ô khóa + nút Lưu; lưu xong **tự kiểm tra khóa** ("Khóa dùng được ✓" hoặc lỗi bằng lời dễ hiểu, ví dụ "Khóa sai", "Hết lượt miễn phí trong phút này").
2. **Tự chọn model dịch:** thử lần lượt `gemini-3.5-flash-lite` → model kế tiếp còn dùng được; gặp 404 thì bỏ model đó, gặp 503 thì thử lại / chuyển model. Người dùng không thấy tên model. Ô chọn model và tùy chọn kỹ thuật dời vào mục **Nâng cao** (ẩn).
3. **Nút "Lấy khóa miễn phí"**: mở trang tạo khóa của Google AI Studio + hướng dẫn 3 bước tiếng Việt (có thể dùng hình đơn giản / chữ, không chụp ảnh giao diện Google).
4. **Giữ cách gọi Gemini như hiện tại** (3 câu ngữ cảnh, không luồng, không gửi bản thứ hai) theo báo cáo việc 06.
5. **Gộp câu khi câu đến dày:** nếu đang có ≥ 2 câu chờ dịch thì gộp 2–3 câu vào một lần gọi (trả về tách đúng từng câu), để không vượt **15 yêu cầu / phút** của khóa miễn phí. Có test.
6. **Báo chậm cho người dùng:** khi bản dịch về chậm > 3 s nhiều lần, hiện một dòng nhỏ: "Khóa miễn phí của Google đang đông, bản dịch có thể chậm vài giây." (không làm phiền liên tục).
7. Không có khóa: app vẫn chạy phụ đề tiếng gốc, ô kiểu phụ đề tự để "Tiếng gốc".
8. Build Release, tự chạy thử, cập nhật README và báo cáo `bao-cao/YYYY-MM-DD-hoan-thien.md` (kèm **các bước founder test**), mở PR, không gộp, dừng.
