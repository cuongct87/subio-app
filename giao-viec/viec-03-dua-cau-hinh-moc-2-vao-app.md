# Giao việc cho Kiro – Subio: đưa kết quả Mốc 2 vào app

- **Founder duyệt:** 20/11/2026. **Nhánh:** tiếp tục `poc/moc-2`. Không tự gộp.
- Dựa trên `bao-cao/2026-11-20-moc-2.md` (mục "Đề xuất").

## Làm
1. **Cấu hình mặc định:** model base; chạy card đồ họa (Vulkan), lỗi hoặc không có thì tự quay về CPU; chờ im lặng 0,5 s; đoạn tối đa 6 s cắt ở chỗ ngắt nhỏ nhất; **chữ hiện dần mỗi 1 s chỉ bật khi chạy card đồ họa** (CPU thì tắt). Chữ tạm màu nhạt, chữ chính thức thay thế khi chốt đoạn.
2. **Ô chọn ngôn ngữ của video** trên màn hình chính: Tự nhận diện (mặc định), Anh, Nhật, Hàn, Trung, Tây Ban Nha. Nhớ lựa chọn lần trước.
3. **Tiếng Trung: ô chọn chữ Giản thể / Phồn thể** (chỉ hiện khi chọn Trung). App tự đặt câu mồi tương ứng.
4. **Lọc chữ bịa** của Whisper: bỏ các dòng kiểu "(字幕:…)", "字幕由…", "ご視聴ありがとうございました" khi đoạn đó gần như không có tiếng nói, chuỗi lặp "んんんん"… Ghi danh sách mẫu lọc trong code, có test.
5. Hiện trên màn hình chính: đang chạy **card đồ họa hay CPU**.
6. Cập nhật README và báo cáo `bao-cao/2026-11-20-moc-2.md` (mục cuối: "Đã đưa vào app").
7. Build, test; tự chạy thử app thật 1 lần với Chrome để chắc không lỗi.
8. Mở Pull Request `poc/moc-2` → `main`, **không gộp**. Dừng.

## Founder chạy thử sau đó (viết sẵn các bước trong báo cáo)
- YouTube tiếng Nhật, Hàn, Trung (chọn sẵn ngôn ngữ; Trung thử cả giản thể và phồn thể).
- **Đeo tai nghe** có dây / Bluetooth: phụ đề vẫn chạy.
- Video nói liền mạch (bài giảng): chữ đầu tiên phải hiện trong vài giây, không còn chờ 15 giây.
