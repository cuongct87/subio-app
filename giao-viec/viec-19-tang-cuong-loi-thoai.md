# Việc 19 · Chế độ "Tăng cường lời thoại" (Enhanced Dialogue) — 13/12/2026

**Người làm:** Gemini (Antigravity), trên laptop founder.
**Nền:** `main` mới nhất (hiện là `f016f4d`).
**Nhánh:** `gemini/subio-19-tang-cuong-loi-thoai`. Mở **1 Pull Request vào `main`**, **không tự gộp**. Founder duyệt.
**Không đụng Việc 18** (mở mã nguồn), việc đó vẫn đang chờ.

## Vì sao

Founder dùng Subio ngày 12/12: **vẫn bị hụt lời nhỏ**. Chỗ **2–3 người nói chuyện nhỏ tiếng thì Subio không ra chữ**.

Chế độ mới phải xử lý được 5 trường hợp:
1. Diễn viên **nói thì thầm**.
2. **2–3 người** nói với âm lượng khác nhau.
3. **Lời nhỏ, nhạc nền lớn**.
4. Người nói **ở xa**.
5. Đang nói thì **ngập ngừng, ngắt quãng**.

**Nguyên tắc founder:** làm cho **âm thanh rõ lời hơn trước khi đưa vào VAD**. **Không** hạ ngưỡng VAD để rồi không ai nói mà Subio vẫn sinh phụ đề. Không cài phần mềm ngoài, không tốn thêm token API.

## Claude đã đọc mã (đã kiểm trên `f016f4d`, chưa chạy thử)

Thứ tự hiện tại:
`ProcessLoopbackCapture` → `StreamingResampler` → `SpeechSegmenter.ProcessFrame` (`InputLevelNormalizer.ScaleFrame` → `SileroVad.Predict` → `InputLevelNormalizer.Observe`) → Whisper/SenseVoice/Gemini.

Những điểm gây hụt lời:
- **Bắt tiếng ở 16 kHz mono** (`ProcessLoopbackCapture.CandidateFormats`, thử `16000,1` trước, có cờ `AUTOCONVERTPCM`). Windows **trộn mọi kênh thành 1** trước khi Subio nhận. Vì vậy **mất hẳn thông tin trái/phải**, không tách được lời (thường ở giữa) khỏi nhạc (thường trải hai bên).
- **`InputLevelNormalizer` chỉ tăng âm khi VAD đã nghi có tiếng nói** (`ProbMin = 0.15`). Lời quá nhỏ hoặc chìm dưới nhạc thì VAD không nghi, nên bộ tăng **không bao giờ bật** (vòng luẩn quẩn).
- Bộ này **tăng đều mọi tần số**: lời to lên thì nhạc cũng to lên, **tỉ lệ lời/nhạc không đổi**.
- **Một mức "giọng chuẩn" chung** (`_speechLevel`) cho mọi người nói: người to kéo mức lên, người nhỏ ngay sau đó bị tăng thiếu.
- Mã đang **bù bằng cách hạ ngưỡng**: `AdaptiveThresholds` tự hạ tới 70%, thêm mức "Rất nhạy 0,10" trong `VadSensitivityPresets`. Đây đúng là hướng founder muốn tránh.
- Đã có sẵn `AsrBypassGain`: ASR nghe bản gốc, VAD nghe bản đã tăng. Lý do: đo thấy tăng âm thẳng vào ASR làm sai chữ nhiều hơn. **Giữ ý này.**

## Luật của việc này

- **Không chồng bộ khuếch đại.** Khi bật chế độ mới, bộ tăng mới **thay** `InputLevelNormalizer`, không chạy cả hai.
- **Không hạ ngưỡng VAD.** Trong chế độ mới: ngưỡng mặc định 0,25 / 0,175 và **tắt `AdaptiveThresholds`**.
- **Tắt chế độ thì Subio chạy y hệt bản hiện tại** (100% thông số cũ).
- **Miễn phí, chạy trên máy.** Không dịch vụ trả phí, không thư viện GPL/AGPL. Thư viện mới phải ghi rõ giấy phép trong báo cáo.
- **Không đưa file model lên Git.** Nếu cần model, app tự tải lần đầu như Silero.

## Việc cần làm (theo thứ tự)

### A. Bộ thử và số đo "trước khi sửa" (làm trước)

1. Mở rộng `tools/Subio.Probe` (cạnh `VadBench.cs`), thêm lệnh `dialogbench <thư mục clip>`. Lệnh chạy cùng một đường xử lý với app trên file wav, **so bật/tắt chế độ mới**.
2. Bộ clip thử, mỗi loại vài đoạn 30–60 giây. Dùng `tools/ghi-bo-thu.cmd` hoặc clip founder gửi:
   - thì thầm;
   - 2–3 người nói to nhỏ khác nhau;
   - lời nhỏ + nhạc nền lớn;
   - người nói ở xa / phòng vang;
   - nói ngập ngừng, ngắt quãng;
   - **chỉ có nhạc, không ai nói** (bắt buộc);
   - **im lặng / tiếng ồn nền** (bắt buộc).
3. Ghi 3 con số cho mỗi loại:
   - **Bắt được bao nhiêu câu** (so với lời thật);
   - **Sai chữ (CER)**, dùng lệnh `cer` có sẵn;
   - **Số phụ đề ma** trên clip không ai nói.
4. Đo **bản hiện tại** trước để có mốc so sánh.

### B. Giai đoạn 1: xử lý âm thanh nhẹ, không cần model mới

Chỉ chạy khi bật chế độ mới, theo thứ tự trước VAD:

1. **Bắt tiếng stereo 48 kHz** (bỏ qua `16000,1`). Đổi sang mono bằng cách **giữ phần giữa (L+R), giảm phần hai bên (L−R)**. Lời thoại phim thường ở giữa, nhạc và tiếng vang trải hai bên. Nguồn mono thật thì bước này tự không làm gì.
2. **Lọc dải lời nói:** cắt tiếng trầm dưới khoảng 100 Hz (trống, bass), nhấn nhẹ dải 1–4 kHz. Dùng bộ lọc biquad đơn giản, không cần thư viện.
3. **Bộ tăng lời mới thay `InputLevelNormalizer`:**
   - ước lượng **mức nền** (nhạc/ồn), bằng cách bám mức thấp nhất trong vài giây;
   - tăng theo **độ nổi của tiếng so với nền**, **không chờ VAD**, nên thì thầm vẫn được tăng;
   - **bám nhanh khoảng 0,3 giây** để người nhỏ nói ngay sau người to vẫn được tăng đủ;
   - nền đứng yên (nhạc đều, ồn đều) **không** bị tăng;
   - trần tăng giữ như cũ (12 lần ≈ 21,6 dB), có chặn đỉnh để không vỡ tiếng.
4. **Ngập ngừng:** chỉ trong chế độ này, chờ lâu hơn một chút trước khi chốt câu (đo thử `MinSilenceMs` 400–500 ms). Gộp mẩu quá ngắn vào câu bên cạnh thay vì bỏ.
5. **ASR nghe bản nào:** đo 3 phương án rồi chọn bản tốt nhất theo CER:
   - bản gốc;
   - bản đã lọc nhưng chưa tăng;
   - bản đã xử lý đầy đủ.

### C. Giai đoạn 2: khử ồn bằng model nhỏ (CHỈ làm nếu B chưa đạt, hỏi founder trước)

- Ứng viên: **RNNoise** (BSD-3) hoặc **DeepFilterNet** (MIT / Apache-2.0) qua OnnxRuntime có sẵn. **Kiểm lại giấy phép** trước khi dùng.
- Chạy ở 48 kHz, trước bước đổi về 16 kHz. App tự tải model lần đầu.
- Đo thêm **CPU tăng bao nhiêu %** khi xem phim.

### D. Giao diện

- Thêm **1 công tắc "Tăng cường lời thoại"** trong mục Nâng cao.
- **Mặc định TẮT** cho tới khi founder thử và duyệt.

## Nghiệm thu

- Clip **chỉ nhạc** và **im lặng**: **phụ đề ma = 0** (bằng hoặc ít hơn bản hiện tại).
- 5 trường hợp khó: **bắt được nhiều câu hơn rõ rệt** so với bản hiện tại.
- Sai chữ (CER) **không xấu hơn** bản hiện tại.
- Tắt chế độ: kết quả **giống hệt** bản hiện tại.
- `dotnet build` + test hiện có chạy xanh.
- Build bản chạy thử mới ở `C:\Users\cuong\Desktop\Subio-viec19-<ngày>\`. **Không ghi đè** các bản cũ.

## Báo cáo

Ghi `bao-cao/YYYY-MM-DD-viec-19.md` trên nhánh, gồm:
- bảng số đo **trước / sau** cho từng loại clip;
- tách rõ **đã chạy thử thật** và **chưa kiểm**;
- giấy phép thư viện mới (nếu có);
- số credit đã dùng.

Dòng đầu báo cáo ghi người làm như các việc trước (`[Gemini … – qua Antigravity]`).
