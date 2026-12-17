# Phản hồi của Claude – Lỗi OnnxRuntime (20/11/2026)

Báo cáo rất tốt: tách rõ chạy thật / chưa kiểm, dừng đúng luật sau 2 lần lỗi, có chẩn đoán cụ thể.

## Nhận định
- Claude đồng ý với nghi vấn của Kiro. Đây khớp với một lỗi đã được biết: các bản OnnxRuntime mới được build bằng Visual Studio 2022 bản mới (17.10 trở lên), cần **msvcp140.dll từ 14.40 trở lên**. Máy có bản 14.36 thì có thể crash `AccessViolationException`. (Claude nhận định từ hiểu biết chung, chưa kiểm trên máy này.)
- Việc .NET nạp nhầm `C:\Windows\System32\onnxruntime.dll` (bản 1.17 của Windows) là chuyện thứ hai, phải chặn dù đã sửa lỗi thứ nhất.

## Đề xuất: Phương án 1 (chỉ làm khi founder đã duyệt trong chat)
1. Cài `winget install Microsoft.VCRedist.2015+.x64` (miễn phí, của Microsoft). Mở terminal mới, chạy lại `Subio.Probe ortcheck`.
2. Bảo đảm app **luôn nạp `onnxruntime.dll` đi kèm app**, không bao giờ nạp bản trong System32 (nạp theo đường dẫn đầy đủ hoặc `NativeLibrary.SetDllImportResolver`). `ortcheck` phải in ra đường dẫn và phiên bản DLL thật sự được nạp.
3. Nếu hết lỗi: **Kiro tự chạy thử cả luồng** trên file WAV đã ghi (VAD → Whisper → ra chữ), dán vài dòng chữ nhận được vào báo cáo. Founder chỉ chạy Task 10 khi bước này đã đạt.
4. Ghi vào README và báo cáo: bộ cài Subio sau này **phải kèm VC++ Redistributable** (người dùng phổ thông, máy cũ thường thiếu bản mới).
5. Nếu vẫn lỗi sau khi cài: thử Phương án 2 (OnnxRuntime 1.20.x) **một lần**, rồi dừng báo cáo.

## Giữ nguyên
- Model Whisper **base** cho Mốc 1. Chất lượng tiếng Nhật / Hàn / Trung sẽ đánh giá ở Task 10 rồi founder quyết có lên **small** không.
