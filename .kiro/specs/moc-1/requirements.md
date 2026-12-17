# Mốc 1 – Yêu cầu

Nguồn: `giao-viec/viec-01-poc-bat-tieng.md`. Phạm vi: bắt tiếng 1 app, lọc im lặng, nghe ra chữ trên máy, hiện phụ đề tiếng gốc. Không dịch, không gọi API.

1. **Chọn app.** Hiển thị danh sách app đang phát âm thanh (tên + biểu tượng); người dùng chọn 1 app.
2. **Bắt tiếng theo app.** Chỉ bắt âm thanh của tiến trình đã chọn (WASAPI Process Loopback, theo PID). Tiếng app khác không lọt vào.
3. **Lọc im lặng.** Silero VAD (OnnxRuntime) cắt thành các đoạn có tiếng nói.
4. **Nghe ra chữ.** Whisper.net chạy trên máy, model base hoặc small, tự tải lần đầu vào thư mục dữ liệu của app. Model không đưa lên Git.
5. **Phụ đề.** Cửa sổ trong suốt, luôn trên cùng, chuột bấm xuyên qua, kéo đổi vị trí được. Hiển thị đúng chữ Anh, Nhật, Hàn, Trung (không ra ô vuông).
6. **Log độ trễ.** Ghi mili giây từ lúc đoạn tiếng kết thúc đến lúc chữ hiện; có số trung bình.
7. **README.** Hướng dẫn build và chạy từng bước cho người không rành lập trình; liệt kê thư viện và giấy phép (MIT, Apache 2.0, BSD).
8. **Ràng buộc.** Không dịch, không API, không khóa, không trả phí; không đóng gói cài đặt.

## Tiêu chí xong
- Chạy được với YouTube trên Chrome và VLC.
- Tiếng app khác phát cùng lúc không lọt vào phụ đề.
- Phụ đề Anh, Nhật, Hàn, Trung đúng chữ.
- Log có độ trễ trung bình.
- Thư viện đều có giấy phép cho phép bán app.
