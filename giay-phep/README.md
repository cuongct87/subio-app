# Giấy phép model nghe (lưu ngày 20/11/2026, việc 05)

Bản sao giấy phép **tại thời điểm Kiro đọc**, để luật sư của founder xem. Giấy phép có thể đổi; luôn đối chiếu lại link gốc.

| Model | Giấy phép trọng số | Bản dùng để đo | Giấy phép bản chuyển đổi | Kết luận của Kiro (chưa phải ý kiến luật sư) |
| --- | --- | --- | --- | --- |
| Qwen3-ASR-0.6B (Alibaba / Qwen) | **Apache 2.0** (thẻ model Hugging Face `Qwen/Qwen3-ASR-0.6B`: `license: apache-2.0`) | `sherpa-onnx-qwen3-asr-0.6B-int8-2026-03-25` (GitHub release `k2-fsa/sherpa-onnx`, tag `asr-models`) | Do dự án sherpa-onnx (Apache 2.0) chuyển, dùng script của kho `Wasser1462/Qwen3-ASR-onnx` (kho này **không ghi giấy phép**, nhưng script không đi kèm model). Bản chuyển là sản phẩm phái sinh của trọng số Apache 2.0. | Được dùng thương mại theo Apache 2.0 (giữ thông báo bản quyền, ghi nguồn). Nhờ luật sư xác nhận phần bản chuyển đổi. |
| SenseVoice-Small (FunAudioLLM / Alibaba) | **FunASR Model Open Source License 1.1** – bản sao: `funasr-model-license-1.1.txt` | Đã đo bản sherpa-onnx (`csukuangfj/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-2024-07-17`) ở Mốc 2 | Nhóm SenseVoice làm rõ (README chính thức, mục License): **cho phép thương mại với trọng số chính thức** nếu tuân thủ giấy phép; mục 3 chỉ là miễn trừ trách nhiệm; phải ghi nguồn và giữ tên model (mục 2.2). **Phần làm rõ chỉ áp cho trọng số chính thức**, bản chuyển của bên thứ ba phải kiểm riêng. Bản sao: `sensevoice-readme-license.txt` | Có khả năng được thương mại nếu dùng trọng số chính thức. **Chờ luật sư của founder xác nhận.** |
| Moonshine (Moonshine AI / Useful Sensors) | **MIT** cho mọi model **streaming** và model tiếng Anh. **Moonshine Community License** (cấm dùng khi doanh thu > 1 triệu USD/năm, phải đăng ký) cho các model **không streaming** khác tiếng Anh: Nhật Base/Tiny, Hàn Tiny, Trung Base/Tiny, … – bản sao: `moonshine-license.txt` | Streaming MIT: Nhật Small/Tiny, Trung Tiny, Anh. **Hàn: chỉ có bản Community → không đo.** | Các bản Moonshine Nhật / Hàn / Trung có sẵn trong sherpa-onnx (`sherpa-onnx-moonshine-*-ja/ko/zh-quantized-2026-02-27`) là bản **không streaming = Community** → không dùng. | Chỉ bản streaming MIT là đạt. |

Nguồn đọc (20/11/2026):
- https://huggingface.co/Qwen/Qwen3-ASR-0.6B (README, `license: apache-2.0`)
- https://k2-fsa.github.io/sherpa/onnx/qwen3-asr/pretrained.html
- https://github.com/modelscope/FunASR/blob/main/MODEL_LICENSE
- https://github.com/FunAudioLLM/SenseVoice (README, mục License) và https://github.com/QwenAudio/SenseVoice/issues/334#issuecomment-5083546605
- https://github.com/moonshine-ai/moonshine/blob/main/LICENSE và `docs/models/available-models.md`

## Mốc 3 (20/11/2026): SenseVoice đưa vào app

- Founder đã hỏi luật sư: được dùng SenseVoice-Small trong app thương mại theo giấy phép hiện tại (`phan-hoi/2026-11-20-giay-phep-sensevoice.md`).
- File model app dùng: tự chuyển từ trọng số chính thức `FunAudioLLM/SenseVoiceSmall` trên GitHub Actions (run 44729161849 trên `main`, quy trình `.github/workflows/sensevoice-onnx.yml`; snapshot Hugging Face `3847d57b6bdf2dd8875cb1508d2af43d80a16bf7`).
- `funasr-model-license-1.1-nguyen-van.txt`: bản **nguyên văn đầy đủ** (tiếng Trung + tiếng Anh) mà quy trình GitHub tải từ https://raw.githubusercontent.com/modelscope/FunASR/main/MODEL_LICENSE lúc chuyển model (11:41 UTC ngày 20/11/2026). Vẫn là bản 1.1, cùng nội dung với `funasr-model-license-1.1.txt` (bản đó chỉ chép phần tiếng Anh).
- Câu ghi nguồn bắt buộc (màn hình Giới thiệu + README): **"Nhận dạng giọng nói: SenseVoice-Small – Alibaba FunAudioLLM (FunASR Model License 1.1)"**.
- Mỗi lần phát hành: kiểm lại MODEL_LICENSE trên GitHub FunASR; đổi thì báo founder trước khi phát hành.
