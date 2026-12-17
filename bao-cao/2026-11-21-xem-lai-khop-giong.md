# Việc 13 – Xem lại video thì phụ đề hiện đúng lúc giọng nói – báo cáo

Nhánh: `poc/tu-dong`. Không gộp vào main. Code: commit `543d41a`, sửa sau các lần đo `926cdde`, `4353f95`.
Đo trên laptop founder, khóa ShopAIKey, Chrome YouTube.

## Đã làm

- **Kịch bản** (`SubtitleMemory.Script()`): các câu đã lưu của video, theo đúng thứ tự trong file bộ nhớ. File cũ không có số thứ tự, nên thứ tự dòng chính là thứ tự nghe; vẫn dùng được, không phải đổi định dạng file. Lần xem sau ghi lại câu cũ → bỏ trùng khi đọc.
  - Kiro **không** lưu thêm "độ dài lời nói / khoảng lặng" (việc giao ghi "nếu có"): cách dò vị trí hiện tại không cần, và giữ file bộ nhớ như cũ thì bản cũ / mới đọc chung được.
- **Dò vị trí** (`ScriptFollower`, `src/Subio.Core/Translation/ScriptFollower.cs`): câu chốt khớp một câu trong kịch bản (giống ≥ 90%, hoặc nằm gọn trong câu đã lưu khi lần này cắt đoạn khác). Khớp 2 câu liền nhau, hoặc 1 câu dài ≥ 20 ký tự → "chắc chắn" đang ở đó. Gần vị trí đã khớp thì cho giống ≥ 80%, và nhận cả trường hợp lần này nghe **2 câu đã lưu thành 1** (ví dụ "As well." + "So." → "As well so.").
- **Hiện sớm:** pipeline báo sự kiện mới `SpeechStarted` ngay khi Silero VAD thấy tiếng người bắt đầu một đoạn → nếu đang chắc chắn vị trí, hiện luôn **câu tiếng Việt kế tiếp** đã lưu (chữ trắng).
- **Đoán sai:** chữ tạm không khớp đầu câu đã đoán, hoặc chữ chốt khớp câu ở chỗ khác (tua) → ẩn câu đoán ngay, dò lại. Sai 2 lần liền → thôi đoán tới khi dò lại chắc chắn.
- **Câu mới** (đoạn lần trước chưa xem): dịch như thường rồi chèn vào kịch bản ngay sau vị trí đang theo. Một câu mới không bị tính là "đoán sai" (lần trước có thể cắt mất câu đó); 2 câu mới liền nhau thì thôi đoán.
- Câu có trong kịch bản **không gọi API** (kể cả khi gộp câu). Ô **"Xem lại: hiện đúng lúc nói"** trong Nâng cao, mặc định bật.
- Log thêm dòng `kichban`: `doan-dung` (câu đoán lúc bắt đầu nói là đúng), `doan-sai` (đã ẩn), `khop-sau` (không đoán kịp, khớp kịch bản lúc chốt câu – giống cách cũ), `moi` (câu chưa có, dịch như thường) và số ms từ lúc bắt đầu nói tới lúc tiếng Việt đúng hiện.

## Đo

Cùng 2 video founder dùng: tiếng Anh "Learn English with My Everyday Makeup Routine | Slow British English" và tiếng Nhật "BakaJP #3". Kiro bấm Bắt đầu bằng script, không làm gì khác.
- **Lượt 1:** cất bộ nhớ của video trước khi đo, xem từ 0:00 (tiếng Anh 4 phút, tiếng Nhật 3 phút).
- **Lượt 2 trở đi:** xem lại từ 0:00. Riêng tiếng Anh, ở giây thứ 150 tua thêm khoảng 30 giây (bấm phím L của YouTube 3 lần).

Lượt 1 tiếng Anh chỉ có tiếng ở khoảng 1 phút đầu (13 câu), sau đó Chrome thôi phát tiếng (có thể do quảng cáo hoặc video bị dừng), nên lượt 2 tiếng Anh có nhiều câu "mới". Lượt 3, 4 xem lại tiếp, lúc này bộ nhớ đã có đủ đoạn 4 phút.

Cách đọc bảng:
- **Đúng lúc chữ tạm:** câu tiếng Việt đã lưu hiện ngay khi có chữ tạm đầu tiên, và đúng câu.
- **Hiện rồi ẩn:** câu sai đã hiện ra rồi bị ẩn đi (rối mắt).
- **Khớp khi chốt:** chỉ khớp được bộ nhớ lúc chốt câu, giống cách cũ trước việc 13.
- Ms tính **từ lúc người bắt đầu nói** tới lúc tiếng Việt đúng hiện.

| Lượt | Bản | Câu | Gọi API | Đúng lúc chữ tạm / đầu câu | Hiện rồi ẩn | Khớp khi chốt (trung vị / 90%) | Câu mới |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Anh 1 (xem lần đầu) | – | 13 | 10 | – | – | – | 10 |
| Anh 2 | `543d41a` (đoán lúc bắt đầu nói) | 62 | 40 | 2 (0 ms) | 6 | 9 (4,0 s / 6,1 s) | 43 |
| Anh 3 | `926cdde` (đoán lúc bắt đầu nói, đã sửa câu gộp / câu mới) | 62 | 15 | 5 (0 ms) | **30** | 37 (4,1 s / 6,1 s) | 13 |
| **Anh 4** | `4353f95` (**chờ chữ tạm đầu tiên**) | 60 | **4** | **23** (1,1 s / 2,1 s) | **7** | 28 (3,5 s / 5,9 s) | 4 |
| Nhật 1 (xem lần đầu) | – | 40 | 34 | – | – | – | 32 |
| Nhật 2 | `543d41a` | 41 | 6 | 11 (0 ms) | 10 | 18 (3,0 s / 5,4 s) | 6 |
| Nhật 3 | `926cdde` | 41 | 6 | 11 (0 ms) | 14 | 20 (2,7 s / 6,0 s) | 4 |
| **Nhật 4** | `4353f95` | 41 | **1** | **16** (1,7 s / 2,6 s) | **4** | 19 (2,3 s / 3,2 s) | 0 |

Nhận xét:
- **Không tốn API khi xem lại:** tiếng Nhật giảm từ 34 lần gọi (lượt 1) xuống 6 (lượt 2, 3). Tiếng Anh giảm từ 40 xuống 15 ở lượt 3. Phần còn lại là câu lần trước chưa có (bộ nhớ lượt 1 tiếng Anh chỉ có 1 phút).
- **Đoán ngay lúc bắt đầu nói (bản đầu `543d41a` và `926cdde`): hỏng vì đoán sai quá nhiều.** Lượt 3 tiếng Anh có 30 lần câu sai hiện ra rồi biến mất, chỉ 5 lần đúng, tức khoảng 8 giây lại nháy một câu sai. Lý do: lúc mới có tiếng chưa biết người nói đang ở câu nào. Lần này SenseVoice lại hay cắt câu khác lần trước (gộp / tách câu, câu ngắn "So.", "Okay."), nên câu "kế tiếp" trong kịch bản thường không phải câu đang nói.
- **Kiro tự quyết đổi cách làm (bản `4353f95`):** không hiện gì lúc mới có tiếng. Chờ **chữ tạm đầu tiên** (khoảng 1–1,5 s sau lúc bắt đầu nói), khớp đầu 1 trong 2 câu kế tiếp của kịch bản thì hiện câu tiếng Việt đã lưu, không khớp thì chờ chốt câu như thường. Đánh đổi: chậm hơn khoảng 1 giây so với đoán lúc bắt đầu nói, nhưng gần như không còn hiện sai, và vẫn sớm hơn nhiều so với chờ chốt câu (3–4 giây). Lý do chọn: câu sai hiện rồi biến mất làm khách mất tin vào phụ đề, tệ hơn là trễ 1 giây.
- **Kết quả bản `4353f95` (lượt 4):**
  - Câu sai hiện rồi ẩn giảm từ 30 xuống **7** (tiếng Anh, 4 phút) và từ 14 xuống **4** (tiếng Nhật, 3 phút).
  - Câu hiện đúng ngay từ chữ tạm tăng lên **23 / 60** (tiếng Anh) và **16 / 41** (tiếng Nhật). Các câu này hiện khoảng 1,1–1,7 s sau lúc bắt đầu nói (trung vị), thường là trước khi người nói dứt câu.
  - Phần còn lại khớp bộ nhớ lúc chốt câu (2,3–3,5 s sau lúc bắt đầu nói), như cách cũ, vẫn không tốn API.
  - Gọi API khi xem lại: tiếng Anh **4** lần, tiếng Nhật **1** lần, trong khi lượt xem đầu là 40 và 34 lần.
- Tính từ lúc người nói **dứt** câu (dòng `hien` trong log), ở lượt 4 tiếng Việt hiện sớm hơn: tiếng Anh trung vị −1,6 s, tiếng Nhật −0,4 s; 90% câu hiện chậm nhất 0,1 s sau khi dứt câu. So với lần xem đầu (việc 10b: tiếng Anh +1,7 s / 90% 4–5 s) thì xem lại không còn trễ. Lưu ý: số này tính cả lúc câu đoán sai đã hiện.
- **Còn yếu:** các câu rất ngắn ("So.", "Okay.", "Today.") không có chữ tạm (quá ngắn) nên chỉ khớp lúc chốt câu, khoảng 1 s. Câu SenseVoice nghe khác lần trước nhiều (ví dụ lần này nghe "I EV and this is a video" thay vì "Hi, my name is Evie and this") thì không khớp.

Ảnh lượt xem lại (tiếng Anh, chế độ Tiếng Việt):

![Xem lại](anh/2026-11-21-viec13-xem-lai.png)

## Test

**234/234 đạt** (14 test mới cho việc 13):
- dò vị trí: chắc chắn khi khớp 2 câu liền nhau hoặc 1 câu dài;
- hiện câu khi chữ tạm khớp đầu câu, kể cả khi lần này bỏ mất 1 câu;
- ẩn khi chữ tạm sau không còn khớp;
- tua (khớp câu ở chỗ khác);
- 2 lần sai liền thì thôi đoán, dò lại thì đoán tiếp;
- 1 câu mới vẫn theo, 2 câu mới liền nhau thì thôi;
- chèn câu mới đúng chỗ;
- 2 câu đã lưu nghe thành 1;
- cắt câu ngắn hơn lần trước;
- bỏ trùng khi xem nhiều lần;
- thứ tự câu trong file bộ nhớ;
- hiện / ẩn trên khung phụ đề.

## Chưa làm / chưa kiểm tra

- Mới đo trên 2 video, mỗi video 3–4 phút. Phim / vlog nói nhanh, nhiều người nói chưa đo.
- Xem lại mà **tua lùi** chưa đo riêng; logic giống tua tới: khớp câu ở chỗ khác thì dò lại, có test.
- Bộ nhớ của mỗi video là một file; xem lại nhiều lần thì file dài thêm (câu cũ được ghi lại). Đọc lên thì bỏ trùng; chưa dọn file.

## Credit

Kiro không xem được số credit. Founder xem ở trang Usage của Kiro.
