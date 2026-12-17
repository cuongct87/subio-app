# Giao việc cho Devin – Subio việc 15: bản dùng riêng, nghe được giọng nhỏ và nhiều người nói (04/12/2026)

## Quyết định founder (04/12/2026 09:47)
- **Subio không phát hành thương mại nữa, chỉ nâng cấp để founder dùng riêng.**
- Hệ quả: ưu tiên **chất lượng nghe – dịch** hơn tiết kiệm lượt gọi API (founder dùng khóa Gemini của mình). Không làm thêm việc phục vụ khách lạ (cửa hàng Microsoft, gợi ý shop khóa, tự chọn model theo RAM…). Không cần xóa code cũ, chỉ không đầu tư thêm.
- Kiến trúc đã chốt giữ nguyên (C# .NET 8 + WPF, WASAPI Process Loopback, Silero VAD, SenseVoice/Whisper, Gemini). Không thêm dịch vụ trả phí mới, không đưa khóa / model lên Git.

## Lỗi founder gặp khi dùng thật (04/12)
1. **Lúc dịch lúc không** (“ba hồi dịch ba hồi không”).
2. **Nhiều người nói chuyện** cùng lúc thì nghe/dịch sai lung tung.
3. **Giọng nói nhỏ, thì thào** thì **không dịch gì cả**.

Và 4 lỗi cũ chưa sửa (xem `phan-hoi/2026-11-22-tam-dung-subio.md`): chạy vài phút thì ngừng dịch; toàn màn hình không hiện phụ đề; màu chữ tự động có lúc xám mờ; chuyển video không tự dịch tiếp.

## Claude đã đọc code (giả thuyết – Devin phải xác nhận bằng log thật)
- **Giọng thì thào:** không có bước tăng âm lượng trước VAD; `SpeechSegmenterOptions.StartThreshold = 0.5` → tiếng nhỏ không bao giờ vượt ngưỡng, đoạn đó coi là im lặng, không gửi nghe chữ.
- **Nhiều người nói:** không có khoảng lặng nên đoạn bị cắt cứng ở `MaxSpeechMs = 6000`; SenseVoice/Whisper vốn nghe 1 người/lúc. Hàng chờ ASR (`_jobs`) không giới hạn → khi nói liên tục có thể dồn hàng, phụ đề trễ dần rồi nhảy cục.
- PR #8 (`devin/subio-translation-hardening`, chưa gộp) đã có: bỏ đoạn quá cũ (MaxStaleMs), kênh audio bounded, nhận đổi video theo tiêu đề cửa sổ. **Dùng lại, không làm lại.**

## Nhánh
Tạo nhánh mới `devin/subio-15-dung-rieng` **từ `devin/subio-translation-hardening`** (đã chứa PR #8 + main). Mở **1 PR vào `main`**, ghi rõ PR này bao gồm luôn PR #8 (founder duyệt PR mới thì đóng #8). Không tự gộp main.

## Việc cần làm (theo thứ tự)

### A. Nhật ký chẩn đoán (làm trước, để thấy lỗi thật)
- Mỗi phiên ghi 1 file log trong thư mục dữ liệu của app (vd `%LOCALAPPDATA%\Subio\logs\yyyyMMdd-HHmmss.log`), mỗi 1 giây một dòng: mức âm (RMS dBFS) trước/sau tăng âm, xác suất VAD lớn nhất, đang nói/không, số job chờ ASR, số đoạn bị bỏ, thời gian ASR, thời gian dịch, lỗi API (mã lỗi, không ghi khóa).
- Thêm dòng sự kiện: bắt đầu/dừng, đổi app/video, đổi toàn màn hình, lỗi bắt tiếng (WASAPI), pipeline Faulted.
- Nút/menu “Mở thư mục nhật ký” trong phần Nâng cao. Giữ tối đa 20 file gần nhất.

### B. Giọng nhỏ, thì thào
- Thêm bộ **tự cân âm lượng (AGC)** trên tiếng 16 kHz mono, đặt **trước VAD và trước ASR**:
  - Mục tiêu khoảng −20 dBFS RMS; tăng tối đa +24 dB; tăng/giảm mượt (attack nhanh ~50 ms, release chậm ~500 ms); có giới hạn đỉnh để không vỡ tiếng.
  - **Không khuếch đại khi gần như im lặng** (dưới khoảng −60 dBFS) để không biến tiếng ồn nền thành “tiếng nói”.
- Hạ ngưỡng VAD mặc định: `StartThreshold` 0.5 → **0.35**, `EndThreshold` 0.35 → **0.2** (để trong cài đặt Nâng cao, đổi được).
- Kiểm: 1 đoạn video thì thào/ASMR tiếng Nhật hoặc Hàn + 1 đoạn nói to bình thường. Ghi trước/sau: số câu ra, có bị “bịa chữ” khi im lặng không.

### C. Nhiều người nói / nói liên tục / lúc dịch lúc không
1. Xác nhận bằng log A: hàng chờ ASR có dồn không, đoạn bị bỏ bao nhiêu, ASR có chậm hơn thời gian thật không.
2. Thêm chế độ **“Gemini nghe”**: gửi thẳng đoạn tiếng (WAV 16 kHz, dùng `GeminiClient` phần audio đã có) cho Gemini để **vừa nghe vừa dịch** sang tiếng Việt, áp dụng **mọi ngôn ngữ** (không chỉ Nhật/Hàn). Yêu cầu Gemini giữ đúng lời từng người khi nhiều người nói, bỏ tiếng nhạc/tiếng cười, trả cả câu gốc + câu Việt (cho chế độ Song ngữ / Tiếng gốc).
   - Cho chạy **song song 2–3 lượt gọi**, phụ đề vẫn hiện **đúng thứ tự** đoạn.
   - Gemini lỗi / vượt giới hạn / chậm quá 4 giây → tự dùng nghe trên máy (SenseVoice/Whisper) + dịch như cũ cho đoạn đó, không im lặng.
   - Cài đặt (Nâng cao): **“Chất lượng nghe: Gemini nghe (chính xác) – mặc định / Trên máy (nhanh)”**. Founder dùng riêng nên mặc định Gemini nghe.
   - Khi dùng Gemini nghe vẫn lưu vào bộ nhớ phụ đề theo video như cũ (xem lại không gọi API).
3. Khi nói liên tục không có khoảng lặng: giữ cắt ở chỗ nhỏ tiếng nhất (`CutAtSoftestPause`), cân nhắc `MaxSpeechMs` 6 s → 8 s cho chế độ Gemini nghe (câu trọn hơn). Ghi lý do chọn.

### D. 4 lỗi cũ
1. **Vài phút thì ngừng dịch:** tìm nguyên nhân bằng log A (ví dụ WASAPI mất luồng khi quảng cáo / đổi thiết bị âm thanh, pipeline Faulted, hàng dịch kẹt). Sửa tận gốc + tự khởi động lại luồng bắt tiếng khi mất.
2. **Toàn màn hình không hiện phụ đề:** phụ đề phải nổi trên YouTube toàn màn hình (Chrome F11 / nút toàn màn hình), Media Player, VLC.
3. **Màu chữ xám mờ:** chỉ dùng **2 màu rõ** (trắng hoặc đen theo độ sáng nền), đổi hẳn, không chuyển dần dừng giữa chừng; mặc định founder đã chọn ở việc 14 vẫn giữ.
4. **Chuyển video:** kiểm phần nhận đổi video của PR #8 ngoài đời thật (YouTube bấm video khác, VLC mở file khác) → tự dịch tiếp, không phải bấm lại.

## Chạy thử thật (trên laptop founder, Devin tự chạy)
Chạy **liên tục 30 phút**, ghi log A, trong đó có:
- YouTube Chrome có quảng cáo, chuyển 2–3 video, bật/tắt toàn màn hình.
- 1 video talk show / gameshow **nhiều người nói** (Nhật hoặc Hàn).
- 1 video **thì thào / nói nhỏ**.
- 1 file phim trên VLC hoặc Media Player.
Nếu không có khóa Gemini trên máy thì ghi rõ phần Gemini nghe **chưa chạy thử thật**, chỉ chạy phần trên máy.

## Kiểm tra code
`dotnet build` + `dotnet test` đạt. Thêm test cho AGC (tiếng nhỏ được kéo lên, im lặng không bị kéo) và cho thứ tự phụ đề khi Gemini chạy song song.

## Bàn giao
- Đóng gói **1 bản zip dùng thử** như các lần trước (founder giải nén là chạy), ghi đường dẫn trong báo cáo.
- Báo cáo tiếng Việt `bao-cao/2026-12-04-viec-15.md`: đã làm / chưa làm; **tách rõ đã chạy thử thật và chưa kiểm**; số liệu trước/sau (số câu ra với đoạn thì thào, độ trễ p50/p95, số đoạn bỏ trong 30 phút); ảnh chụp toàn màn hình có phụ đề; **ghi số credit Devin đã dùng**.
- Câu hỏi cho founder (nếu có) để cuối báo cáo.
