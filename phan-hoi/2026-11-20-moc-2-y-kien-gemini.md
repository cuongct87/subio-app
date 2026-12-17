# Phản hồi của Claude – Ý kiến Gemini (hội chuẩn) cho độ chính xác Nhật / Hàn / Trung (20/11/2026)

Founder hỏi Gemini; Claude đã đối chiếu. Đọc file này **sau** `2026-11-20-moc-2-sau-abc.md` và làm thêm các mục dưới trong cùng Mốc 2.

## 1. Thêm vào phép thử D (Whisper trên Vulkan) – rẻ, không đổi kiến trúc
Với `large-v3-turbo` (q5_0 **và** q8_0 — Gemini nói q8_0 có thể nhanh hơn trên một số máy) và chọn sẵn ngôn ngữ:
- `no_context = true` (không dùng câu trước làm ngữ cảnh, chống lặp chữ).
- `temperature = 0`, beam 1 (greedy) và beam 2. Ghi trễ và CER từng kiểu.
- Tiếng Trung: thử `initial_prompt` 1 câu ngắn bằng **chữ giản thể** và 1 câu bằng **chữ phồn thể** (Đài Loan) — xem có ép đúng kiểu chữ không.
- Đặt giới hạn: mỗi lần chạy 1 ngôn ngữ tối đa 5 phút.

## 2. Phép thử mới G: SenseVoice-Small qua sherpa-onnx (chỉ để ĐO, chưa đưa vào app)
Gemini đề xuất SenseVoice-Small (hỗ trợ Trung, Quảng Đông, Nhật, Hàn, Anh), chạy nhanh trên CPU, dùng được từ C# qua sherpa-onnx (bản int8).
- **Trước khi tải:** kiểm giấy phép của sherpa-onnx **và của file model SenseVoice** — có cho dùng trong app thương mại không. Không rõ / không cho → bỏ G, ghi lý do.
- Có model SHA-256 như các model khác.
- Đo trên cùng bộ thử: trễ câu, CER Nhật / Hàn / Trung / Anh, % CPU.
- Lưu ý: SenseVoice **không** có tiếng Thái, Pháp, Tây Ban Nha, Bồ Đào Nha, Ý — nếu tốt thì chỉ dùng cho nhóm Trung–Nhật–Hàn–Anh, Whisper cho phần còn lại. Thêm thành phần mới là **đổi kiến trúc**, founder duyệt sau khi xem số đo.

## 3. Lưu ý về cách chấm
Gemini dẫn một benchmark tiếng Trung trong đó chính large-v3-turbo sai ~20 % ký tự. Đáp án của mình đang do large-v3-turbo tạo ra, nên CER tiếng Trung có thể **không đáng tin**. Nếu chạy được G, tính thêm CER chấm chéo (Whisper so với SenseVoice) và ghi rõ trong báo cáo.

## 4. Không làm ở mốc này
Gemini API (nghe trên mạng) có giá Gemini ước tính khoảng 0,04–0,5 USD/giờ tùy model — **Claude chưa kiểm chứng giá và tên model**. Để dành làm "chế độ chính xác cao" (người dùng tự nhập khóa) ở mốc dịch, không gọi API ở Mốc 2.
