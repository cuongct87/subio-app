# Phản hồi của Claude – Founder chốt model nghe (20/11/2026)

## Quyết định (founder duyệt)
1. **SenseVoice-Small là model chính** cho Nhật, Trung, Anh, Hàn — chạy CPU. **Whisper** giữ cho các tiếng khác và làm dự phòng (tự chuyển khi SenseVoice lỗi).
2. **Bỏ Moonshine** (SenseVoice đã đạt; không thêm thư viện mới). Dừng việc 05, cập nhật báo cáo việc 05 ghi quyết định này.
3. File model SenseVoice **tự chuyển từ trọng số chính thức trên GitHub Actions**: workflow `.github/workflows/sensevoice-onnx.yml` (Claude đã tạo và chạy). Kết quả là artifact `sensevoice-small-onnx-int8` gồm `model.int8.onnx`, `tokens.txt`, `SHA256SUMS.txt`, `NGUON-GOC.txt`, bản giấy phép.

## Kiro làm (gộp vào việc 04 – Mốc 3, nhánh `poc/moc-3` từ `main`)
- Lấy model: `gh run download <run-id> -n sensevoice-small-onnx-int8 -R cuongct87/subio`, kiểm SHA-256 theo `SHA256SUMS.txt`. **Không** dùng bản sherpa-onnx đã tải trước đó cho app.
- Đưa SenseVoice vào app qua gói NuGet sherpa-onnx (Apache 2.0) sau interface nhận dạng chung (cùng chỗ với Whisper), luôn **chọn sẵn ngôn ngữ** khi người dùng đã chọn.
- Chọn model tự động: ngôn ngữ video là Nhật/Trung/Anh/Hàn (hoặc Tự nhận diện) → SenseVoice; tiếng khác → Whisper.
- Màn hình Giới thiệu + README: "Nhận dạng giọng nói: SenseVoice-Small – Alibaba FunAudioLLM (FunASR Model License 1.1)"; lưu giấy phép vào `giay-phep/`.
- Chữ hiện dần: kiểm lại với SenseVoice (model này không trả chữ dần theo từ; có thể chạy lại đoạn đang dở mỗi 1 s như Whisper — đo và báo).

## Chưa giải quyết (ghi vào báo cáo, founder quyết sau)
App phát cho người dùng phải **tải model từ nơi công khai** (repo subio đang riêng tư). Phương án: GitHub Release ở một repo công khai riêng chỉ chứa file model + giấy phép + nguồn gốc. Chưa làm.

## Cập nhật: đã chuyển xong (Claude, 20/11/2026 18:45)
- Lần chạy thành công: https://github.com/cuongct87/subio/actions/runs/44729161849 — artifact `sensevoice-small-onnx-int8`.
- Trọng số chính thức: Hugging Face `FunAudioLLM/SenseVoiceSmall`, snapshot `3847d57b6bdf2dd8875cb1508d2af43d80a16bf7`.
- SHA-256: `model.int8.onnx` = `c71f0ce00bec95b07744e116345e33d8cbbe08cef896382cf907bf4b51a2cd51`, `tokens.txt` = `f449eb28dc567533d7fa59be34e2abca8784f771850c78a47fb731a31429a1dc`.
- **File `model.int8.onnx` trùng từng byte với bản sherpa-onnx đã đo ở Mốc 2 (G1/G2)** → số đo G1/G2 áp dụng đúng cho bản tự chuyển.
- Lệnh lấy: `gh run download 44729161849 -n sensevoice-small-onnx-int8 -R cuongct87/subio` (artifact giữ 90 ngày; cần lưu thêm bản sao trước khi hết hạn).
