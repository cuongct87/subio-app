# Mốc 3 – Danh sách task (theo `giao-viec/viec-04-moc-3-dich-gemini.md`, `phan-hoi/2026-11-20-chot-sensevoice.md`, `phan-hoi/2026-11-20-moc-3-tra-loi.md`, `YEU-CAU-FOUNDER.md`)

Nhánh `poc/moc-3` từ `main`. Không đổi kiến trúc: vẫn WASAPI Process Loopback → Silero VAD → nhận dạng trên máy → dịch qua API (BYOK).

## A. SenseVoice vào app
- [x] A0. Sửa quy trình `sensevoice-onnx.yml` (`dynamo=False`). Run trên main 44729161849 và trên nhánh 44729093475: cùng SHA-256.
- [x] A1. Một onnxruntime 1.28.2 (sherpa-onnx) cho cả Silero VAD và SenseVoice; lõi dùng `Microsoft.ML.OnnxRuntime.Managed` 1.28.0.
- [x] A2. `SenseVoiceTranscriber` (`ITranscriber`), luôn truyền ngôn ngữ đã chọn.
- [x] A3. App tự tải model từ GitHub Release công khai `cuongct87/subio-models` (`ModelSources`), kiểm SHA-256; lỗi thì dùng Whisper. Đã tải thật (96 s).
- [x] A4. Tự chọn model: ja / zh (giản + phồn) / en / ko / auto → SenseVoice; tiếng khác → Whisper.
- [x] A5. Chữ hiện dần với SenseVoice trên CPU (M3A / M3P).
- [x] A6. Giới thiệu + README + `giay-phep/`.
- [x] A7. Trung phồn thể: SenseVoice + OpenCC `s2twp` (OpenccNetLib 1.7.1, MIT).

## B. Dịch Gemini (BYOK)
- [x] B1. Khóa mã hóa DPAPI, không ghi log, nút Xóa khóa.
- [x] B2. Interactions API, `store=false`, 3 câu ngữ cảnh, bỏ dòng chép lại câu gốc.
- [x] B3. Đo: 2.5-flash-lite 404 (không cho người dùng mới), 3.1-flash-lite 40–50% bị 503, 3.5-flash-lite đạt → mặc định.
- [x] B4. Hàng dịch riêng, song song 3 câu, thử lại 1 lần với 503 / 429, bỏ câu chờ > 15 s.

## C. Phụ đề và cửa sổ
- [x] C1–C4. Ô "Phụ đề hiện bằng", thanh nút trên phụ đề + Ctrl+Alt+M, tự thu nhỏ, chữ gốc nhạt khi chờ bản dịch. (Chưa thử bằng mắt khi chạy: nhờ founder.)

## D. Ghi nhớ phụ đề
- [x] D1–D3. Lưu theo video, dùng lại bản dịch khi câu giống ≥ 90%, nút "Phụ đề đã lưu".

## E. Gemini nghe + dịch (ja / ko)
- [x] E1–E2. Đo 3.5-flash-lite: ja CER 23,0% (SenseVoice 12,8%), ko 20,7% (SenseVoice 21,5%), 4–6 s / đoạn, ~0,18 USD / giờ. 3.1-flash-lite: 46–59 s / đoạn, dừng. Tổng âm thanh gửi: 180 s.

## F. Kết thúc
- [x] F1. Build Release, 66/66 test, thử thật trên Chrome (file bộ thử phát trong Chrome) có dịch.
- [x] F2. Báo cáo `bao-cao/2026-11-20-moc-3.md`, mở Pull Request, không gộp.
