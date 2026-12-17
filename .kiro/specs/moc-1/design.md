# Mốc 1 – Thiết kế

Giữ nguyên kiến trúc đã chốt: C# .NET 8, WPF.

## Luồng
`ProcessLister` → người dùng chọn PID → `ProcessLoopbackCapture` (PCM) → resample 16 kHz mono → `SileroVad` → gom đoạn tiếng nói → `WhisperTranscriber` → `SubtitleWindow`. `LatencyLogger` đo từ lúc VAD chốt hết đoạn đến lúc chữ được gán vào cửa sổ.

## Thành phần (solution `Subio`)
- `Subio.Core`: `Audio/ProcessLoopbackCapture` (tự viết lớp COM gọi `ActivateAudioInterfaceAsync` với `AUDIOCLIENT_ACTIVATION_PARAMS`, chế độ include process tree), `Audio/Resampler`, `Vad/SileroVad`, `Asr/WhisperTranscriber`, `Models/ModelDownloader`, `Diagnostics/LatencyLogger`.
- `Subio.App` (WPF): `MainWindow` (chọn app), `SubtitleWindow`.
- `Subio.Tests`: kiểm thử phần không cần âm thanh thật (resample, gom đoạn VAD với mẫu cho trước, tính độ trễ).

## Điểm kỹ thuật
- Process Loopback cần Windows 10 build 20348 trở lên (hoặc Windows 11). Ghi vào README.
- Danh sách app: lấy phiên âm thanh đang hoạt động qua WASAPI `IAudioSessionManager2`, kèm tên và biểu tượng từ file exe.
- Cửa sổ phụ đề: `WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW`, `Topmost`. Chuột xuyên qua thì không kéo được, nên cần chế độ khoá/mở khoá vị trí (phím tắt hoặc nút ở cửa sổ chính).
- Font phụ đề: dùng font hệ thống có fallback CJK (ví dụ Yu Gothic UI, Malgun Gothic, Microsoft YaHei UI).
- Whisper.net: gói `Whisper.net` + runtime CPU (`Whisper.net.Runtime`); tự nhận ngôn ngữ.
- Model tải từ nguồn công khai lần đầu, lưu vào `%LOCALAPPDATA%\Subio\models`.
- Thư viện dự kiến: Whisper.net (MIT), Microsoft.ML.OnnxRuntime (MIT), Silero VAD (MIT). Cần kiểm lại giấy phép khi cài.
