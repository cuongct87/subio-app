# Việc 12 – Nghiên cứu bộ dịch nháp chạy trên máy – báo cáo

Nhánh: `poc/dich-tren-may` (tạo từ `poc/tu-dong`). Không gộp vào main. **Chỉ nghiên cứu, không đổi code app.**

## Kết luận ngắn

- **Không hướng nào đạt đủ 4 điều kiện** founder đặt (12:19). Vì vậy Kiro **không đưa vào app**, không tạo nhánh `poc/dich-nhap`.
- **Lý do chính:**
  - Giấy phép dữ liệu huấn luyện của 2 ứng viên tốt nhất (Opus-MT, M2M100) chưa xác minh được là cho dùng thương mại. Riêng dữ liệu của Opus-MT ghi CC-BY-NC-SA, tức phi thương mại.
  - Chất lượng chưa đạt 4/5 câu hiểu đúng cho mọi tiếng: tiếng Anh chỉ 3/5 ở cả Opus-MT và M2M100.
- Bộ dịch trên máy thì đủ nhanh: Opus-MT 29 ms / câu, M2M100 118 ms / câu.
- Hai hướng còn lại kém xa:
  - **Kho câu song ngữ + tìm câu gần nhất:** câu tìm được sai nghĩa gần hết.
  - **Bộ nhớ câu dùng chung giữa các video:** chỉ 1% câu trúng trên dữ liệu thật của founder.
- **Đề xuất:**
  - Giữ hướng hiện tại: dịch sớm bằng khóa shop (việc 10b), và với video đã xem thì dùng bộ nhớ + đi theo kịch bản (việc 13).
  - Nếu sau này muốn có bản nháp trên máy: chỉ đáng cho **tiếng Nhật (Opus-MT ja-vi 4/5)** và **tiếng Trung (Opus-MT zh-vi 4/5)**, và phải sau khi luật sư xác nhận được dùng thương mại.

Script đo nằm ở `tools/dich-tren-may/`:
- `chuan-bi.ps1`: tạo môi trường Python, tải 8 model từ Hugging Face, chuyển sang CTranslate2 int8.
- `bench.py`: đo tốc độ / RAM / bản dịch.
- `bo-nho-chung.py`: đo bộ nhớ câu dùng chung.
- `kho-cau.py`: thử kho câu song ngữ.

Model và kho câu để ở `%LOCALAPPDATA%\Subio\models\dich-thu` (khoảng 2,3 GB), **không** đưa lên Git. Xóa thư mục đó và `%LOCALAPPDATA%\Subio\venv-dich` là sạch.

## Bảng giấy phép và ngôn ngữ (Kiro tra trang chính thức ngày 21/11/2026)

| Ứng viên | en / ja / ko / zh → vi | Giấy phép model | Lưu ý dữ liệu huấn luyện | Dung lượng (gốc) | Chạy trên .NET | Kết luận |
| --- | --- | --- | --- | --- | --- | --- |
| **Opus-MT** (Helsinki-NLP) – [en-vi](https://huggingface.co/Helsinki-NLP/opus-mt-en-vi), [ja-vi](https://huggingface.co/Helsinki-NLP/opus-mt-ja-vi), [zh-vi](https://huggingface.co/Helsinki-NLP/opus-mt-zh-vi) | en, ja, zh: thẳng. **ko: không có ko-vi**, phải đi vòng ko→en→vi ([ko-en](https://huggingface.co/Helsinki-NLP/opus-mt-ko-en)) | Apache 2.0 (ghi trên thẻ model) | Huấn luyện từ dữ liệu OPUS / Tatoeba-Challenge. Trang [Tatoeba-Challenge](https://github.com/Helsinki-NLP/Tatoeba-Challenge) ghi dữ liệu là **CC-BY-NC-SA 4.0**. Model ghi Apache 2.0 nhưng **dữ liệu có điều khoản phi thương mại**: cần founder hỏi luật sư trước khi bán | ~300 MB mỗi cặp (fp32), int8 nhỏ hơn nhiều | ONNX Runtime đã có trong app (có bản ONNX [Xenova/opus-mt-en-vi](https://huggingface.co/Xenova/opus-mt-en-vi), cần tự viết tách từ SentencePiece + vòng giải mã), hoặc CTranslate2 qua tiến trình phụ | **Đo** |
| **M2M100-418M** – [facebook/m2m100_418M](https://huggingface.co/facebook/m2m100_418M) | Cả 4 tiếng thẳng, một model | **MIT** | Dữ liệu CCMatrix / CCAligned (theo bài báo). Kiro chưa xác minh điều khoản dữ liệu | ~1,9 GB fp32 (int8 ~0,5 GB) | Tự xuất ONNX hoặc CTranslate2 | **Đo** |
| **Qwen3-0.6B** – [Qwen/Qwen3-0.6B](https://huggingface.co/Qwen/Qwen3-0.6B) | Đa ngôn ngữ (có tiếng Việt), dịch bằng câu lệnh | **Apache 2.0** | Không công bố chi tiết | ~1,5 GB bf16 | ONNX Runtime GenAI / llama.cpp / CTranslate2. Sinh từng chữ trên CPU nên **khó đạt ≤ 0,3 s** | **Đo** (để so) |
| Argos Translate | Chỉ en↔vi; ja/ko → vi phải đi vòng qua tiếng Anh | Code MIT; từng gói model **chưa xác minh** (nhiều gói làm từ Opus-MT) | Như Opus-MT | – | Bên trong là CTranslate2, không có API C# | Bỏ (trùng Opus-MT) |
| MADLAD-400-3B-MT – [google/madlad400-3b-mt](https://huggingface.co/google/madlad400-3b-mt) | Cả 4 tiếng thẳng | Apache 2.0 | Chưa xác minh | 3 tỷ tham số (GGUF q4 ~1 GB) | CTranslate2 / llama.cpp | Bỏ: quá nặng cho ≤ 0,3 s |
| **NLLB-200** | Có | **CC-BY-NC 4.0** ([thẻ model](https://huggingface.co/facebook/nllb-200-distilled-600M)) – **cấm thương mại** | – | – | – | **Loại** |
| VinAI vinai-translate-en2vi-v2 | Chỉ en→vi | **AGPL-3.0** ([thẻ model](https://huggingface.co/vinai/vinai-translate-en2vi-v2)) – bắt mở mã app | – | ~2,5 GB | – | **Loại** |
| Hunyuan-MT-7B | Có | Tencent Hunyuan Community License: **không áp dụng ở EU, Anh, Hàn Quốc** | – | ~16 GB | – | **Loại** |
| Đầu dịch web không chính thức (ví dụ "Google Translate GTX") | – | Trái điều khoản | – | – | – | **Loại** (theo việc giao) |

Chưa xác minh: giấy phép Qwen2.5, Gemma 3, Seed-X, Phi; giấy phép từng gói Argos; giấy phép dữ liệu của M2M100.

**CTranslate2** ([GitHub](https://github.com/OpenNMT/CTranslate2)) chỉ có API Python và C++, không có API C# chính thức. Đưa vào app phải viết lớp bọc C++ (DLL) hoặc chạy tiến trình phụ. Hướng nhẹ hơn là chạy thẳng bằng ONNX Runtime đã có trong app (bản ONNX của Opus-MT có sẵn cho en-vi). Riêng ja-vi / zh-vi chưa có bản ONNX dựng sẵn, phải tự xuất.

## Mục 2 – Đo trên laptop founder (đã chạy thật)

Cách đo:
- CPU laptop founder (i5-12500H, 16 GB RAM). CTranslate2 4.9 int8, **4 luồng** để chừa CPU cho Subio. Mỗi lần dịch 1 câu, giải mã tham lam (greedy).
- Bộ câu B3 (việc 06): chữ gốc SenseVoice, tiếng Anh 13 câu, Nhật 16, Hàn 17, Trung 19.
- Lúc đo Subio không chạy, nên số dưới đây là lúc máy rảnh.

| Ứng viên | Nạp lần đầu | Dịch 1 câu: trung vị / chậm nhất | RAM thêm khi chạy | Dung lượng tải thêm (int8) | ≤ 0,3 s? |
| --- | --- | --- | --- | --- | --- |
| **Opus-MT** (en-vi, ja-vi, zh-vi thẳng; ko đi vòng ko-en → en-vi) | 0,7 s | **29 ms / 77 ms** | 404 MB | 324 MB (4 model) | Có |
| Opus-MT, mọi tiếng đi vòng qua tiếng Anh | 0,7 s | 37 ms / 96 ms | 395 MB | 322 MB | Có |
| **M2M100-418M** (1 model cho cả 4 tiếng) | 0,6 s | **118 ms / 374 ms** | 537 MB | 496 MB | Có (trung vị) |
| Qwen3-0.6B (dịch bằng câu lệnh) | 4,0 s | 229 ms / 605 ms | 1 149 MB | 618 MB | Sát ngưỡng |

Theo từng tiếng (trung vị / chậm nhất, ms):
- Opus-MT: en 34/70, ja 15/34, ko 40/77, zh 24/44.
- M2M100: en 209/374, ja 93/139, ko 108/182, zh 150/257.
- Qwen3: en 390/605, ja 185/356, ko 208/350, zh 237/465.

Cả 4 ứng viên đều dưới 3 GB RAM và dưới 4 GB tải thêm. Kiro chưa đo lúc Subio đang nghe cùng lúc. Với M2M100 / Qwen thì 4 luồng CPU chạy cùng SenseVoice có thể làm Subio nghe chậm đi; Opus-MT nhẹ hơn nhiều.

### Chất lượng – 5 câu mẫu mỗi tiếng (founder tự so; Kiro chấm "hiểu đúng ý chính")

Tiếng Anh:

| # | Chữ gốc | Gemini 3.5 flash-lite | Opus-MT | M2M100 | Qwen3-0.6B |
| --- | --- | --- | --- | --- | --- |
| 0 | The in the wild, like out there, like in the world, the only way to improve. | Ngoài đời thực, cách duy nhất để tiến bộ là | Trong hoang dã, như ngoài kia, như trên thế giới, cách duy nhất để cải thiện. | Trong rừng, như ở ngoài, như trên thế giới, là cách duy nhất để cải thiện. | Trong thế giới, giống như ở ngoài, giống như trong đó, chỉ cách tốt nhất để cải thiện. |
| 1 | Is to listen, So today I am going to speak. | Là lắng nghe, nên hôm nay tôi sẽ phát biểu. | Là lắng nghe, vì vậy hôm nay tôi sẽ nói. | Đã để lắng nghe, vì vậy hôm nay tôi sẽ nói. | Điều này là nghe, Vì vậy hôm nay tôi sẽ nói. |
| 2 | At you for 45 minutes. | Nói chuyện với các bạn trong 45 phút. | Còn anh thì khoảng 45 phút. | Ở bạn trong 45 phút. | 45 phút |
| 3 | We are going to have a chat for about 45 minutes and this will help you. | Chúng ta sẽ trò chuyện trong khoảng 45 phút và điều này sẽ giúp ích cho các bạn. | Chúng ta sẽ nói chuyện trong 45 phút nữa và cái này sẽ giúp anh. | Chúng tôi sẽ có một cuộc trò chuyện trong khoảng 45 phút và điều này sẽ giúp bạn. | Chúng ta sẽ có cuộc trò chuyện khoảng 45 phút và điều này sẽ giúp bạn. |
| 4 | Improve your English. It will help you improve your listening comprehension. It will help you. | giúp các bạn cải thiện tiếng Anh. Nó sẽ giúp các bạn cải thiện khả năng nghe hiểu. Nó sẽ giúp các bạn. | Nó sẽ giúp bạn cải thiện khả năng lắng nghe, giúp bạn lắng nghe. | Tăng cường tiếng Anh của bạn. nó sẽ giúp bạn cải thiện sự hiểu biết lắng nghe của bạn. nó sẽ giúp bạn. | Điều này sẽ giúp bạn cải thiện khả năng nghe. Đôi khi. |
| | **Kiro chấm** | | **3/5** (sai 0, 2) | **3/5** (sai 0, 2) | 2/5 |

Tiếng Nhật:

| # | Chữ gốc | Gemini | Opus-MT | M2M100 | Qwen3-0.6B |
| --- | --- | --- | --- | --- | --- |
| 0 | ませんはい、牛乳。 | Không, có chứ, sữa đây. | Không, sữa. | Không, không, sữa | ngọt |
| 1 | どこですか？ | Ở đâu vậy? | - Ở đâu? | Nơi là? | Vị trí đó? |
| 2 | 牛乳ですね。 | Sữa nhé. | Sữa. | Sữa đúng không? | Cà phê. |
| 3 | こちら です。 | Ở đây ạ. | Đây. | Đây là đây. | Đây là tôi. |
| 4 | こちらです。ありがとうござ。います。 | Của bạn đây. Cảm ơn nhé. | Xin cảm ơn. | Ở đây, cảm ơn anh. | translation: Đây là. Thân được nhận. |
| | **Kiro chấm** | | **4/5** | **4/5** (sai 1) | 1/5 |

Tiếng Hàn:

| # | Chữ gốc | Gemini | Opus-MT (qua tiếng Anh) | M2M100 | Qwen3-0.6B |
| --- | --- | --- | --- | --- | --- |
| 0 | 조금 있따가 주문 할게요. | Chút nữa tôi gọi món nhé. | Tôi sẽ đặt nó trong một thời gian ngắn. | Tôi sẽ đặt hàng một chút. | Đặt món ngay lập tức! |
| 1 | 화장실이 어디에요? | Nhà vệ sinh ở đâu vậy? | Phòng vệ sinh ở đâu? | Phòng tắm ở đâu? | Trung tâm phòng tắm. |
| 2 | 화장 실은 2 층 에 있 어요. | Nhà vệ sinh ở tầng 2 ạ. | Tầng hai. | Phòng tắm nằm ở tầng 2. | 2 tầng. |
| 3 | 저희 주문 할게요. | Chúng tôi gọi món nhé. | Chúng tôi sẽ gọi. | Tôi sẽ đặt hàng cho chúng tôi. | Bạn sẽ mua hàng cho mình. |
| 4 | 어떤 걸로 주문하시겠어요? | Quý khách gọi món gì ạ? | Anh sẽ gọi món gì? | Bạn sẽ đặt hàng gì? | Điều gì bạn muốn mua? |
| | **Kiro chấm** | | 3/5 (sai 0, 2) | **4/5** (sai 0) | 1/5 |

Tiếng Trung:

| # | Chữ gốc | Gemini | Opus-MT | M2M100 | Qwen3-0.6B |
| --- | --- | --- | --- | --- | --- |
| 0 | 好不好？ | Được không? | Được chứ? | Ừm ạ? | Có hay không? |
| 1 | 当然好，对了，李老师。 | Tất nhiên là tốt rồi, mà thầy Lý ơi. | Tất nhiên rồi, cô Lee. | - Đúng rồi, đúng rồi, thầy Lee. | Chính xác, rồi đó, cô giáo Li. |
| 2 | 你的周末和我的周末应该完全不一样。 | Cuối tuần của bạn chắc chắn là hoàn toàn khác với cuối tuần của tôi. | Cuối tuần này, tôi và cô sẽ không giống nhau đâu. | Cuối tuần của bạn và cuối tuần của tôi nên hoàn toàn khác nhau. | Chuyến đi của bạn và chuyến đi của tôi nên hoàn toàn khác nhau. |
| 3 | 你还没结婚是吧？ | Anh chưa kết hôn phải không? | Anh vẫn chưa kết hôn, phải không? | Chưa cưới anh đúng không? | Bạn chưa kết hôn là không? |
| 4 | 哈哈对我还是单身。所以。 | Haha, đúng rồi, mình vẫn độc thân. Nên là. | Tôi vẫn độc thân. | Tôi vẫn còn cô đơn, vậy thôi. | Tuyệt vời, tôi vẫn chưa có mối quan hệ. Do đó. |
| | **Kiro chấm** | | **4/5** (sai 2) | 3/5 (sai 0, 3) | 2/5 |

Toàn bộ bản dịch từng câu (cả câu 5 trở đi) ở file Kiro giữ trên máy: `%TEMP%\kiro\bench12.tsv`.

## Mục 5–6 – Bộ nhớ câu dùng chung (đo từ dữ liệu thật của founder, không gọi API)

`bo-nho-chung.py` đọc mọi file bộ nhớ phụ đề trên máy founder, gồm cả các bản Kiro đã cất tạm, rồi xếp theo thời gian. Câu nào đã gặp ở một video **khác** trước đó thì coi là "đã học" (khớp nguyên văn hoặc giống ≥ 90% như `SubtitleMemory`). Mỗi câu chỉ tính 1 lần cho mỗi video; xem lại cùng video không tính vào đây (việc 13 lo phần đó).

| Video (theo thứ tự xem) | Số câu | Trúng bộ nhớ chung | % | Câu ngắn trúng | Câu dài trúng |
| --- | --- | --- | --- | --- | --- |
| Windows PowerShell 5.1 (bộ thử của Kiro) | 32 | 0 | 0% | 0/9 | 0/23 |
| Full Trọn bộ – Luyện Giao tiếp Tiếng Nhật | 9 | 0 | 0% | 0/3 | 0/6 |
| Tổng hợp luyện nghe phản xạ hội thoại Tiếng Nhật | 18 | 1 | 6% | 0/5 | 1/13 |
| Learn English with My Everyday Makeup Routine | 145 | 1 | 1% | 1/45 | 0/100 |
| Giao Tiếp Tiếng Nhật Trong Đời Sống / BakaJP #3 | 101 | 1 | 1% | 1/23 | 0/78 |
| **Tổng** | **305** | **3** | **1%** | 2/85 | 1/220 |

(Câu ngắn = ≤ 4 từ, hoặc ≤ 6 ký tự Trung–Nhật–Hàn.)

Kết luận:
- Với vài video founder xem hôm nay, bộ nhớ dùng chung gần như **không giúp gì** (1%). Câu trúng chỉ là câu rất ngắn kiểu "はい", "So.".
- Có thể có ích hơn với loạt video học giao tiếp lặp lại cùng mẫu câu (cùng kênh, cùng giáo trình), nhưng dữ liệu hiện có quá ít để kết luận.
- **Không đáng làm lúc này.**

## Mục 7–8 – Kho câu song ngữ + tìm câu gần nhất

Giấy phép các kho có tiếng Việt (tra trang chính thức / OPUS ngày 21/11/2026):

| Kho | Có tiếng Việt (số cặp câu) | Giấy phép | Dùng trong app bán? |
| --- | --- | --- | --- |
| **ALT** (NICT) – [trang](https://www2.nict.go.jp/astrec-att/member/mutiyama/ALT/) | en-vi 18 088, ja-vi 18 083, zh-vi 18 088; không có ko | CC BY 4.0 | **Có**, ghi công NICT |
| **Tatoeba** – [điều khoản](https://tatoeba.org/en/terms_of_use) | en-vi 9 846, ja-vi 1 730, zh-vi 461, ko-vi 32 | CC BY 2.0 FR | **Có**, ghi tên tác giả từng câu |
| WikiMatrix – [README](https://github.com/facebookresearch/LASER/tree/main/tasks/WikiMatrix) | en-vi 1,07 triệu, ja-vi 76k, ko-vi 49k, zh-vi 89k | CC BY-SA | Có điều kiện (ShareAlike – cần luật sư) |
| OpenSubtitles | en-vi 37 triệu, ko-vi 18 triệu, ja-vi 1,6 triệu | Không có giấy phép mở (phụ đề phim có bản quyền, người dùng tự dịch) | **Không** |
| TED2020 | ~320k mỗi cặp | CC BY-NC-ND (TED cấm dùng trong app thu tiền) | **Không** |
| PhoMT (VinAI) | en-vi 3 triệu | Chỉ nghiên cứu / giáo dục, cấm phân phối | **Không** |
| CCAligned, CCMatrix, NLLB data, QED, KDE / GNOME / Ubuntu, bible, EVBCorpus, MTet | có | Không rõ / GPL / không cho phép | **Không** (coi là không) |

Thử nhỏ trên CPU với 2 kho an toàn (ALT + Tatoeba):
- Tải 6,8 MB (zip) từ OPUS, ra 24 620 câu en-vi, 19 802 ja-vi, 18 088 zh-vi, 31 ko-vi.
- Tìm câu gần nhất bằng n-gram ký tự (cosine, không cần model).
- Tốc độ: dựng chỉ mục 2–3 s; tìm 1 câu mất 10–280 ms.
- **Kết quả:** câu gần nhất có độ giống ≥ 0,6 ở en **0/13**, ja **3/16**, zh **0/19**, ko **0/17**. Phần lớn câu tìm được **sai nghĩa**, ví dụ:
  - "At you for 45 minutes." → câu kho "Don't take more than five minutes." → "Đừng lâu hơn năm phút."
  - "화장실이 어디에요?" (nhà vệ sinh ở đâu) → "Tấm hình này có mới không?"
- Rủi ro đúng như founder lo: câu "gần giống" sai nghĩa. Kho an toàn quá nhỏ và văn phong tin tức (ALT là Wikinews), không phải hội thoại. Kho lớn có hội thoại (OpenSubtitles, TED) thì không được phép dùng.
- Kiro đoán app của bạn founder có thể dùng kho kiểu OpenSubtitles. Trong app nội bộ thì được, nhưng **app bán thì không**.

## Mục 9 – So 3 hướng

| Hướng | Tốc độ | Chất lượng (5 câu mẫu) | Dung lượng | Giấy phép | Kết luận |
| --- | --- | --- | --- | --- | --- |
| (a) Bộ dịch máy trên máy – Opus-MT | 29 ms / câu | en 3/5, ja 4/5, ko 3/5, zh 4/5 | ~320 MB, RAM ~400 MB | Model Apache 2.0, **dữ liệu CC-BY-NC-SA** → chưa chắc dùng thương mại | Tốt nhất về tốc độ; chờ luật sư |
| (a) Bộ dịch máy trên máy – M2M100-418M | 118 ms / câu | en 3/5, ja 4/5, ko 4/5, zh 3/5 | ~500 MB, RAM ~540 MB | Model MIT, dữ liệu chưa xác minh | Dự phòng |
| (b) Kho câu song ngữ + câu gần nhất | 10–280 ms | gần như 0 (sai nghĩa) | ~7 MB | Kho an toàn: ALT, Tatoeba (ghi công) | **Không dùng** |
| (c) Bộ nhớ câu dùng chung tự học | < 1 ms | 1% câu trúng | rất nhỏ | Dữ liệu của chính khách | Không đáng làm lúc này |

## Kiểm tra 4 điều kiện "thấy được thì làm luôn"

| Điều kiện | Opus-MT | M2M100 |
| --- | --- | --- |
| Giấy phép model **và** dữ liệu cho phép app bán | **Không chắc**: dữ liệu ghi CC-BY-NC-SA | **Không chắc**: chưa xác minh dữ liệu CCMatrix / CCAligned |
| Dịch nháp ≤ 0,3 s / câu, không làm Subio chậm | Đạt (29 ms) | Đạt trung vị (118 ms), chưa đo khi Subio chạy cùng |
| ≥ 4/5 câu hiểu đúng ý chính | Chỉ ja, zh | Chỉ ja, ko |
| Tải ≤ 4 GB, RAM ≤ ~3 GB | Đạt | Đạt |

→ **Không đưa vào app** (điều kiện 1 không đạt cho cả hai). Không tạo nhánh `poc/dich-nhap`, không zip riêng.

## Câu hỏi cho founder

1. Có muốn hỏi luật sư về giấy phép dữ liệu của Opus-MT (Tatoeba-Challenge, CC-BY-NC-SA) không? Nếu được phép thì Opus-MT ja-vi / zh-vi đủ làm "bản nháp tức thì" cho tiếng Nhật và tiếng Trung, khoảng 30 ms / câu.
2. Có muốn Kiro đo thêm khi Subio đang nghe cùng lúc, để chắc chắn không làm chậm nhận dạng giọng nói?

## Credit

Kiro không xem được số credit. Founder xem ở trang Usage của Kiro.
