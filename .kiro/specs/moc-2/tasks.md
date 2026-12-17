# Mốc 2 – Danh sách task (theo `giao-viec/viec-02-moc-2-toc-do.md`)

Nhánh `poc/moc-2`. Chỉ đo và so sánh; **chưa sửa app** theo cấu hình mới khi founder chưa chọn.

- [x] 0. Tạo nhánh `poc/moc-2` từ `poc/moc-1`; kiểm cấu hình máy (Intel Iris Xe, Vulkan có sẵn; ổ C còn 5 GB).
- [x] 1a. Công cụ ghi bộ thử: `Subio.Probe testset` + `tools/ghi-bo-thu.cmd` (4 file × 60 giây, lưu `%LOCALAPPDATA%\Subio\testset`, không lên Git).
- [ ] 1b. **Founder** ghi 4 file bằng `tools/ghi-bo-thu.cmd`.
- [ ] 1c. Tạo đáp án bằng large-v3-turbo (CPU, chạy 1 lần), lưu `testset/<lang>.ref.txt`. Ghi rõ: đáp án do model tạo, không phải người làm.
- [ ] 1d. Hàm tính CER (chuẩn hóa: bỏ dấu câu, khoảng trắng, chữ thường) + test tự động.
- [ ] 2a. Công cụ đo `Subio.Probe bench`: phát lại file WAV theo **thời gian thực** qua luồng của app (VAD → Whisper), đo trễ tới chữ đầu tiên, trễ tới câu hoàn chỉnh, CER, % CPU.
- [ ] 2b. A – hiện trạng Mốc 1 (base, CPU, im lặng 0,5 s).
- [ ] 2c. B – im lặng 0,3 s; đếm số đoạn bị cắt vụn so với A.
- [ ] 2d. C – Vulkan (`Whisper.net.Runtime.Vulkan` 1.9.1, MIT), tự quay về CPU nếu lỗi.
- [ ] 2e. D – model small; large-v3-turbo nếu C đủ nhanh. Có SHA-256.
- [ ] 2f. E – chữ hiện dần (chạy Whisper trên đoạn đang dở mỗi 0,5–1 s).
- [ ] 3. Bảng so sánh vào `bao-cao/2026-11-20-moc-2.md` + đề xuất cấu hình mặc định và cách tự chọn model theo sức máy. **Dừng** để founder chọn.
