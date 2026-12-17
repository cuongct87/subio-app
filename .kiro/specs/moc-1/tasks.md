# Mốc 1 – Danh sách task

Ghi chú: `[x]` = mã đã viết, build và test tự động đạt. Mỗi dòng ghi rõ cái gì đã chạy thật trên máy founder.

- [x] 0. Cài .NET 8 SDK, tạo solution `Subio` (Core, Windows, App, Tests, Probe). Chạy thật: đạt.
- [x] 1. Màn hình chọn app: liệt kê phiên âm thanh đang phát (tên + biểu tượng), chọn 1. Chạy thật: `Subio.Probe list` liệt kê đúng; giao diện chưa mở thử.
- [x] 2. `ProcessLoopbackCapture` theo PID, test bằng ghi ra file WAV. Chạy thật: **đạt**; tiếng tiến trình khác phát cùng lúc không lọt.
- [x] 3. Resample 16 kHz mono + `SileroVad` + gom đoạn. Chạy thật: **đạt** (sau khi nâng VC++ Redistributable lên 14.52; luôn nạp onnxruntime đi kèm app).
- [x] 4. `ModelDownloader` (kiểm kích thước + SHA-256) + `WhisperTranscriber`. Chạy thật: **đạt** (Whisper base ra đúng chữ tiếng Anh, khoảng 1,8 giây/đoạn).
- [x] 5. Nối luồng đầy đủ: bắt → VAD → Whisper → sự kiện chữ. Chạy thật trên file WAV: đạt; trong app (trực tiếp): chưa.
- [x] 6. `SubtitleWindow`: trong suốt, trên cùng, xuyên chuột, `Ctrl+Alt+L` khóa/mở để kéo, font CJK. Chạy thật: chưa.
- [x] 7. `LatencyLogger`: log từng đoạn + trung bình. Test tự động đạt; chạy thật: chưa.
- [x] 8. Kiểm thử tự động: resample, gom đoạn VAD, độ trễ, tải model + SHA-256 (15 test đạt).
- [x] 9. README từng bước + bảng thư viện và giấy phép + yêu cầu VC++ Redistributable 14.40 trở lên.
- [x] 10. Founder chạy thử tay: Chrome/YouTube và Microsoft Media Player, 4 ngôn ngữ đạt; trễ ~1,8–2,2 s. VLC và 2 app thật cùng lúc chưa thử (chấp nhận cho Mốc 1).
- [ ] 11. Mở Pull Request `poc/moc-1` → `main`, không gộp; báo cáo cuối. Dừng.
