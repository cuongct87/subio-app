# Việc 16 · Sửa 5 lỗi thật từ nền bản 30/11 (`1fb3126`)

- **Founder duyệt:** 12/12/2026
- **Người làm:** Gemini (Antigravity)
- **Repo & nhánh:** `cuongct87/subio`, nhánh `gemini/subio-16-tu-3011` tạo từ đúng commit `1fb3126` (bản 30/11 — bản founder thấy dịch tốt nhất).
- **Môi trường làm:** Clone mới vào `Desktop\subio-16` (không đụng thư mục cũ `Desktop\subio`).

## Nguyên tắc bắt buộc

- Bản 30/11 (`1fb3126`) đang dịch tốt → **mỗi lỗi chỉ sửa ít nhất có thể**, **mỗi lỗi một commit riêng**, **có công tắc tắt được trong Nâng cao**.
- Không đổi kiến trúc, không bật "Gemini nghe" làm mặc định, không bê nguyên code từ nhánh Devin (#9) hay Codex (#10) — chỉ lấy đúng đoạn tối thiểu cần thiết.
- Không chép mã hay câu lệnh AI của app DramaHub (chỉ học ý tưởng), không thêm dịch vụ trả phí, không đưa khóa vào repo, không gộp `main`.

## 5 lỗi cần sửa (theo thứ tự, mỗi lỗi 1 commit)

1. **Chạy 15–20 phút thì dừng hoặc lâu mới dịch lại:**
   - Tìm chỗ lặng lẽ bỏ câu (`MaxStaleMs` 20 giây, `MaxWaitMs` 15 giây, giới hạn 14 lượt/phút).
   - Không vứt câu lặng lẽ: dịch chậm hơn hoặc gộp câu, và hiện `"đang chậm N giây"`. Ghi log khi có câu bị bỏ.
2. **Tiếng Nhật lúc dịch lúc không:**
   - Cổng "video tiếng Việt" (`VietnameseVideoGate`, 3/5 câu) không được khóa khi chữ nghe ra có kana hoặc chữ Hán, hoặc máy nhận là `ja`/`zh`/`ko`.
   - Cổng phải tự mở lại sau một lúc.
   - Thêm ô chọn ngôn ngữ nguồn (`Tự động` / `Nhật` / `Trung` / `Hàn` / `Anh`), có chọn thì truyền xuống máy nghe.
3. **Tua hoặc chuyển video lâu mới dịch:**
   - Khi phát hiện tua (SMTC) hoặc đổi video thì xóa hàng đợi và ngữ cảnh cũ ngay.
   - Chỉ lấy phần tối thiểu từ `HandleSeek` của nhánh Devin (#9).
   - Đổi video thì không nạp lại model.
4. **Giọng nhỏ, thều thào, 2–3 người nói:**
   - Cho chỉnh độ nhạy nghe (ngưỡng VAD) trong Nâng cao.
   - Thử hạ ngưỡng, ghép câu vụn ngắn trước khi dịch.
   - Mặc định giữ như 30/11.
5. **Toàn màn hình mất chữ (làm sau cùng):**
   - Xem log trước, rồi thử cách cho cửa sổ phụ đề nổi trên video toàn màn hình.
   - Không được thì ghi rõ cách né cho founder.

## Build, kiểm thử, PR & báo cáo

- Build bản Windows tự chạy (`win-x64` self-contained), đặt ở thư mục mới trên Desktop, **không ghi đè bản 30/11**.
- Với mỗi lỗi, ghi rõ cách founder tự thử: video nào, làm gì, xem dòng log nào trong `%LOCALAPPDATA%\Subio`.
- Mở Pull Request vào `main`, đầu mô tả ghi tên model, tách rõ đã chạy thử thật và chưa kiểm.
- Báo cáo vào `bao-cao/2026-12-12-viec-16.md`.
