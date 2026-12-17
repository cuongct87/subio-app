# Giao việc cho Kiro – Subio: vòng tuyển chọn model nghe (sau việc 03)

- **Founder duyệt:** 20/11/2026. **Làm sau khi xong việc 03** (PR đã mở). Nhánh `poc/chon-model` từ `poc/moc-2`. Chỉ ĐO, chưa đưa vào app.
- Dùng đúng bộ thử 4 tiếng và cách chấm như Mốc 2, cùng bảng CSV.

## Tiêu chí đạt
Lỗi tiếng **Nhật < 15%**, trễ câu **< 1,5 s**, **chạy được bằng CPU** (bận ≤ 50%) trên laptop founder; giấy phép cho phép app thương mại.

## Thứ tự thử
1. **Qwen3-ASR-0.6B** (Alibaba, Apache 2.0, ~30 ngôn ngữ).
   - Tìm cách chạy từ C#/.NET: sherpa-onnx (Gemini nói có — **chưa ai xác nhận**, kiểm trước), hoặc bản ONNX / GGUF cộng đồng. Ghi rõ dùng bản nào, nguồn, giấy phép của **chính bản chuyển đổi** đó.
   - Đo cả 4 tiếng, và nếu dễ thì thêm 1 file tiếng **Việt** ngắn (để biết sau này dùng được cho chiều Việt → nước ngoài).
2. **SenseVoice-Small bản chính thức** (FunAudioLLM): tải trọng số chính thức, **tự chuyển ONNX** bằng công cụ chính thức, đo lại. Giấy phép: FunASR Model License 1.1 + phần làm rõ trên GitHub SenseVoice (cho thương mại với trọng số chính thức, phải ghi nguồn) — **chờ luật sư của founder xác nhận**. Lưu bản giấy phép hiện tại vào `giay-phep/`.
3. **Moonshine v2 streaming** (ja, ko, zh, en): đọc file LICENSE chính thức **của từng model** (nguồn tin đang mâu thuẫn: MIT hay Moonshine Community License). Chỉ đo model có giấy phép cho thương mại.

## Luật
- Kiểm giấy phép **trước** khi tải. Không rõ → bỏ, ghi lý do.
- SHA-256 cho mọi file model. Không đưa model lên Git.
- Mỗi lần chạy 1 ngôn ngữ tối đa 5 phút. Kẹt 2 lần → bỏ model đó, ghi lý do, chuyển model kế.
- Báo cáo `bao-cao/YYYY-MM-DD-chon-model.md`: bảng so sánh (gồm cả Whisper base làm mốc), giấy phép từng model, đề xuất. Dừng.
