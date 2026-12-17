# Giao việc cho Kiro – Subio: nghiên cứu bộ dịch nháp chạy trên máy (21/11/2026, founder duyệt 11:23)

**Chỉ nghiên cứu + đo. Chưa đưa vào app.** Làm **sau khi việc 11 xong và đã đẩy lên**. Nhánh mới `poc/dich-tren-may` từ `poc/tu-dong`. Không gộp, dừng.

## Mục tiêu
Hướng "lai" (gợi ý của Gemini, Claude đã lọc): **bộ dịch chạy trên máy** dịch **bản nháp tức thì** (mục tiêu ≤ 0,3 s / câu, miễn phí, không cần mạng), sau đó **khóa shop / Gemini dịch chốt** cho đúng nghĩa. Cần biết có bộ dịch nào **đủ tốt và được phép dùng trong app bán** không.

## Làm
1. **Tra cứu** (ghi link trang chính thức / thẻ model):
   - Ứng viên: Opus-MT (Helsinki-NLP, các cặp `en-vi`, `ja-vi`, `zh-vi`, `ko-vi` nếu có), Argos Translate (gói ngôn ngữ), M2M100-418M (MIT), Qwen3 nhỏ (Apache 2.0), các model khác Kiro tìm được.
   - Cho từng ứng viên: **giấy phép model và giấy phép dữ liệu huấn luyện** có cho dùng trong app bán không (cần ghi công thì ghi rõ); có đủ **Anh, Nhật, Hàn, Trung (giản + phồn) → Việt** trực tiếp không, hay phải đi vòng qua tiếng Anh; dung lượng; chạy bằng gì trên .NET (CTranslate2 qua tiến trình phụ, ONNX Runtime đã có trong app…).
   - **Loại ngay:** NLLB (CC-BY-NC, cấm thương mại), các đầu dịch web không chính thức (ví dụ "Google Translate GTX") – trái điều khoản, không dùng cho app bán.
2. **Đo trên laptop founder** (CPU, chạy tiếp được khi Subio đang nghe), tối đa 3 ứng viên có giấy phép ổn:
   - Thời gian dịch 1 câu (trung vị, chậm nhất), RAM, dung lượng tải thêm, thời gian nạp model lần đầu.
   - Chất lượng: **cùng bộ câu B3** (chữ gốc SenseVoice 4 tiếng) – bảng 5 câu mẫu mỗi tiếng: bản dịch trên máy / bản Gemini (đã có từ việc 06) để founder tự so.
3. **Không** tải model lên Git (để trong `%LOCALAPPDATA%\Subio\models`, ghi cách tải). Không đổi code app (chỉ thêm lệnh đo vào `Subio.Probe` nếu cần).
4. Báo cáo `bao-cao/YYYY-MM-DD-dich-tren-may.md`: bảng giấy phép, bảng tốc độ / dung lượng, bảng chất lượng, **đề xuất** (có nên làm "bản nháp tức thì" không, cho tiếng nào). Credit đã dùng. Push, không gộp, dừng chờ founder.

## Thêm (founder duyệt 21/11/2026, 12:05): đo "bộ nhớ câu dùng chung" – không tốn API
Ý founder: Subio học dần như đứa trẻ – câu nào đã dịch thì lưu lại **dùng chung cho mọi video**, lần sau nghe lại câu đó thì hiện tiếng Việt ngay, không gọi API.
5. Dùng các log thật trong `%LOCALAPPDATA%\Subio\logs` (và bộ nhớ phụ đề trong `memory\`) của founder, theo **thứ tự thời gian**: giả lập bộ nhớ dùng chung (mỗi câu đã gặp ở video trước được coi là đã học), đếm **% câu của video sau trúng bộ nhớ** (khớp ≥ 90% như `SubtitleMemory`, và khớp nguyên văn). Có thể dùng / mở rộng `Subio.Probe memory-replay`.
6. Ghi bảng theo từng video (tiếng, số câu, số câu trúng, %), và tách riêng câu ngắn (≤ 4 từ / ≤ 6 ký tự CJK) với câu dài. Không gọi API. Kết luận: có đáng làm không, cho loại video nào (video học giao tiếp lặp câu vs vlog / phim).

## Thêm (founder 21/11/2026, 12:08): hướng "kho câu song ngữ" của app bạn founder
Bạn của founder (app chạy YouTube trên Chrome, trễ tiếng Việt ~1 s, chỉ dùng nội bộ) nói: dùng **bộ từ điển câu nói vài triệu câu** (câu gốc + câu Việt), AI phân tích câu nghe được rồi **chọn câu gần nhất** trong kho để ra bản dịch. Không nhớ lấy kho ở đâu.
7. Tra cứu các kho câu song ngữ công khai có tiếng Việt: OPUS (ví dụ OpenSubtitles, TED2020, WikiMatrix, Tatoeba…), cặp **en-vi, ja-vi, ko-vi, zh-vi**: số câu, nguồn, **giấy phép dữ liệu** (có cho dùng trong app bán không; OpenSubtitles đặc biệt cần xem kỹ điều khoản).
8. Nếu có kho dùng được: thử nhỏ trên CPU – tìm câu gần nghĩa nhất (vector / embeddings chạy trên máy hoặc khớp chuỗi), đo tốc độ, dung lượng, và **% câu B3 tìm được câu đúng nghĩa** (5 câu mẫu mỗi tiếng để founder xem). Lưu ý rủi ro: câu "gần giống" có thể **sai nghĩa** – báo rõ.
9. So 3 hướng trong báo cáo: (a) bộ dịch máy trên máy, (b) kho câu song ngữ + tìm câu gần nhất, (c) bộ nhớ câu dùng chung tự học – tốc độ, chất lượng, dung lượng, giấy phép. Đề xuất cách kết hợp.

## Founder duyệt thêm (21/11/2026, 12:19): "thấy được thì làm luôn"
Sau khi đo xong mục 1–9, **nếu có hướng đạt đủ cả 4 điều kiện** dưới đây thì Kiro **đưa luôn vào app** (không chờ founder duyệt lại), còn không đạt thì chỉ báo cáo:
- Giấy phép model **và** dữ liệu cho phép dùng trong app bán (ghi công nếu cần, thêm vào `giay-phep/`).
- Dịch nháp ≤ 0,3 s / câu trên laptop founder, không làm Subio nghe chậm đi.
- Chất lượng: trong 5 câu mẫu mỗi tiếng, **ít nhất 4 câu hiểu đúng ý chính** (Kiro ghi bảng để founder kiểm).
- Tải thêm **≤ 4 GB** (founder 12:21: app tương tự của bạn founder cài xong hơn 3 GB vẫn chạy tốt), **tải khi khách bật**, tải riêng theo từng tiếng nếu được, không nhét vào zip. Điều quan trọng hơn dung lượng: **RAM khi chạy ≤ ~3 GB** và không làm máy / Subio chậm đi (ghi RAM đo được vào báo cáo).

Cách đưa vào app:
- Ô **"Dịch nháp tức thì"** trong Nâng cao, **mặc định TẮT** cho tới khi founder test xong; chỉ áp dụng cho tiếng đạt điều kiện.
- Bản nháp hiện màu nhạt ngay khi có chữ gốc, rồi **bản dịch chốt** (khóa shop / Gemini, hoặc bộ nhớ) thay vào như hiện tại.
- Làm trên nhánh mới `poc/dich-nhap` từ `poc/tu-dong`, **zip riêng** (Release Pre-release riêng), để không làm hỏng bản test chính của founder.

## Founder chỉnh hướng (21/11/2026, 15:23): ưu tiên CHẠY TỐT, không ép nhỏ
- Máy khách hiện nay **thấp nhất 8 GB RAM, ổ 512 GB**; phổ biến **12 GB RAM** trở lên. Đừng nén / chọn model quá nhỏ làm chất lượng kém đi chỉ để vừa máy yếu.
- **Thay điều kiện dung lượng / RAM ở trên:** ổ đĩa **không giới hạn cứng** (vẫn tải khi khách bật, tải theo tiếng). RAM: chọn model **chất lượng tốt nhất chạy mượt trên máy 8–12 GB** (Subio + Chrome đang phát video vẫn không giật). Ghi RAM / CPU đo được.
- **Tự chọn theo máy:** Subio xem RAM của máy khách và **tự chọn bản model phù hợp** (ví dụ máy 8 GB dùng bản vừa, máy ≥ 16 GB dùng bản lớn hơn nếu có), khách không phải chọn. Có thể đổi trong Nâng cao.
- Các điều kiện khác giữ nguyên: giấy phép cho app bán, dịch nháp đủ nhanh (mục tiêu ≤ 0,3 s / câu), ≥ 4/5 câu mẫu hiểu đúng ý chính.
