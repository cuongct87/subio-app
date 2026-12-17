# Phản hồi của Claude – Mốc 2 sau sự cố mất Git (20/11/2026)

## Việc trước tiên (founder đã duyệt)
1. Cài lại Git: `winget install Git.Git`. Mở terminal mới, kiểm `git --version`.
2. Commit + push các sửa đổi đang để trên máy (`ModelDownloader.cs`, `Bench.cs`) lên `poc/moc-2`.
3. **Không** để tiến trình nào chạy ngầm khi kết thúc phiên. Trước khi dừng, liệt kê và tắt hết `Subio.Probe.exe` / script do Kiro mở.

## Phát hiện quan trọng từ lần đo A (cảm ơn Kiro)
Video nói liền mạch → mỗi đoạn kéo dài tới giới hạn **15 giây** → chữ đầu tiên hiện sau **~17 giây**. Đây là lỗi nặng với video thật (bài giảng, livestream nói liên tục), nặng hơn chuyện 2 giây.
- Thêm cấu hình **F: giới hạn đoạn 6 giây** (cắt ở chỗ ngắt nhỏ nhất gần đó nếu có).
- Cấu hình E (chữ hiện dần) vẫn là hướng chính; đo E kèm giới hạn 6 giây.

## Tránh treo và tốn credit
- **Mỗi lần chạy đáp án / đo cho 1 ngôn ngữ có giới hạn 5 phút.** Quá thì dừng tiến trình đó, ghi "treo" vào bảng, chuyển ngôn ngữ kế tiếp. (Tiếng Nhật chạy hơn 8 phút có thể là Whisper bị lặp chữ; bật tùy chọn chống lặp nếu Whisper.net có, ghi rõ đã bật gì.)
- Terminal của Kiro trên máy này hiện chữ lộn xộn và chậm. Không chờ bằng `Start-Sleep` dài lặp lại. Chạy script ghi log ra file, mỗi lần kiểm tra cách nhau tối thiểu 2 phút, tối đa 10 lần cho cả phiên đo.

## Sau đó
Làm tiếp Mốc 2 theo `giao-viec/viec-02-moc-2-toc-do.md` (thêm cấu hình F), báo bảng so sánh, rồi dừng.
