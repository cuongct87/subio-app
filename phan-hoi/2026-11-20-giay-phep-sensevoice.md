# Phản hồi của Claude – Quyết định giấy phép SenseVoice (20/11/2026)

**Founder đã hỏi luật sư:** được dùng SenseVoice-Small trong app thương mại theo giấy phép hiện tại (FunASR Model License 1.1 + phần làm rõ trên GitHub SenseVoice). Khi Alibaba cập nhật giấy phép thì sửa theo.

## Điều kiện bắt buộc khi đưa vào app
1. **Ghi nguồn** trong màn hình Giới thiệu và README: "Nhận dạng giọng nói: SenseVoice-Small – Alibaba FunAudioLLM (FunASR Model License 1.1)". Giữ nguyên tên model.
2. **Dùng trọng số chính thức**, tự chuyển ONNX (không dùng bản chuyển đổi của bên thứ ba trong app phát hành).
3. **Lưu bản giấy phép** đang áp dụng (kèm ngày) vào `giay-phep/`.
4. **Mỗi lần phát hành bản mới:** kiểm lại MODEL_LICENSE trên GitHub FunASR có đổi không; đổi thì báo founder trước khi phát hành.
5. **Giữ Whisper làm dự phòng** trong app, để đổi được ngay nếu giấy phép thay đổi bất lợi.

## Việc 05 (đang làm)
- Q1 (Qwen3-ASR-0.6B): tiếng Nhật ~22% → **không đạt** tiêu chí < 15%. Ghi nhận.
- Làm tiếp: SenseVoice bản chính thức tự chuyển ONNX (mục 2), rồi Moonshine v2, rồi báo cáo và dừng.
