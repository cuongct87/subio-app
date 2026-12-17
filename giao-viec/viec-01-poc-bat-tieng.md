# Giao việc cho Kiro – Subio, Mốc 1: bắt tiếng + phụ đề tiếng gốc

- **Người giao:** Claude, theo duyệt của founder ngày 20/11/2026
- **Người làm:** Kiro (chế độ Supervised, model **Auto**)
- **Repo làm việc:** `cuongct87/subio` (riêng tư). Làm trên nhánh `poc/moc-1`, **không đẩy thẳng vào main**.
- **Đọc trước:** `AGENTS.md`, hồ sơ dự án `ho-so/subio.md` trong repo `cuongct87/ai-council`, mục 4–6 của đặc tả: https://claude.ai/artifact/1eie5xmkGrC9hmHeX73moE

## Mục tiêu
Chứng minh phần lõi chạy được trên Windows, **không tốn tiền API**: bắt tiếng của đúng 1 app đang phát → lọc im lặng → chuyển thành chữ ngay trên máy → hiện phụ đề tiếng gốc trên màn hình.

## Công nghệ (theo đặc tả mục 5, không tự đổi)
- C# .NET 8, WPF.
- Bắt tiếng: **WASAPI Process Loopback** (bắt theo từng app, theo PID), tự viết lớp gọi COM. Không dùng NAudio bản chuẩn.
- Lọc im lặng: Silero VAD qua Microsoft.ML.OnnxRuntime.
- Nghe ra chữ: **Whisper.net chạy trên máy**. Mốc 1 dùng model nhỏ (base hoặc small) cho nhẹ; tự tải model lần đầu, lưu vào thư mục của app.

## Bước 0 – Kiểm tra quyền (làm trước tiên, gần như không tốn credit)
1. Trong terminal của Kiro: `git pull`, tạo nhánh `poc/moc-1`, đẩy lên GitHub (`git push -u origin poc/moc-1`).
2. Đẩy được → báo founder "Kiro có quyền ghi repo subio" rồi mới làm tiếp. Bị từ chối → **dừng**, chụp lỗi gửi founder.

## Làm
1. Màn hình chọn app: liệt kê các app đang phát âm thanh (tên + biểu tượng), chọn 1.
2. Bắt tiếng của app đã chọn, lọc im lặng, đưa từng đoạn có tiếng nói vào Whisper.
3. Cửa sổ phụ đề: trong suốt, luôn nằm trên cùng, chuột bấm xuyên qua được, kéo đổi vị trí được.
4. Ghi log độ trễ: từ lúc đoạn tiếng kết thúc tới lúc chữ hiện ra (mili giây).
5. README: cách build và chạy cho người không rành lập trình (từng bước).

## Không làm ở Mốc 1
Dịch, gọi bất kỳ API nào, giọng đọc, đăng nhập, cài đặt nâng cao, đóng gói cài đặt.

## Tiêu chí xong (founder tự kiểm được)
- [ ] Chạy được với **YouTube trên Chrome** và với **VLC**.
- [ ] Tiếng của app khác đang phát cùng lúc **không lọt** vào phụ đề.
- [ ] Phụ đề video tiếng **Anh, Nhật, Hàn, Trung** hiện đúng chữ, không ra ô vuông.
- [ ] Có số độ trễ trung bình trong log.
- [ ] Mọi thư viện dùng giấy phép cho phép bán app (MIT, Apache 2.0, BSD); liệt kê trong README.

## Luật
- Mở Pull Request từ `poc/moc-1` vào `main`, **không tự gộp**. Founder duyệt gộp.
- **Dừng sau Mốc 1** và báo cáo, không tự làm sang Mốc 2.
- Kẹt cùng một lỗi quá 2 lần thì dừng, ghi lại lỗi để Claude / Gemini / GPT hội chuẩn.
- Không thêm dịch vụ trả phí, không tạo khóa API.
- Báo cáo cuối: đã làm gì, chưa làm gì, **số credit Kiro đã dùng**, ảnh chụp phụ đề đang chạy.
