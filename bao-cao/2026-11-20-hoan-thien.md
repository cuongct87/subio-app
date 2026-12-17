# Báo cáo Kiro – Việc 07: hoàn thiện để founder test thật (20/11/2026)

Nhánh `poc/hoan-thien` (từ `main`). Theo `giao-viec/viec-07-hoan-thien-de-test.md`, `phan-hoi/2026-11-20-sau-viec-06.md`, `YEU-CAU-FOUNDER.md`. Kiro mở Pull Request, không gộp, dừng.

## ⚠ Đọc trước khi test: khóa miễn phí của anh đã hết lượt hôm nay cho model chính
Google trả lỗi: **khóa miễn phí chỉ được 500 lần gọi mỗi ngày cho mỗi model**. Model `gemini-3.5-flash-lite` của khóa anh **đã hết lượt hôm nay** (phần lớn do Kiro đo ở Mốc 3 và việc 06), Google báo mở lại sau khoảng 16 giờ 30 phút tính từ 22:25, tức **khoảng 15:00 ngày 21/11** (giờ Việt Nam; Google đặt lại hạn mức lúc nửa đêm giờ Mỹ).
- App bản này **tự chuyển sang model sau** (`gemini-3.1-flash-lite`, hạn mức riêng) khi model chính hết lượt trong ngày. Model đó hay bị Google từ chối lúc đông (lỗi 503), nên tối nay bản dịch có thể chậm hoặc thiếu câu.
- **Đề xuất: anh test từ chiều 21/11** để thấy đúng tốc độ bình thường. Tối nay vẫn test được giao diện, khóa, kiểu phụ đề.

## Tóm tắt bằng lời
- Màn hình chính chỉ còn **1 ô khóa + nút Lưu + nút "Lấy khóa miễn phí"**. Lưu xong app **tự kiểm tra khóa** và báo bằng lời dễ hiểu; khóa sai thì không giữ.
- App **tự chọn model dịch**, người dùng không thấy tên model. Model hết lượt trong ngày hoặc bị Google bỏ thì chuyển model sau; Google quá tải (503) thì thử lại, rồi thử model sau. Ô chọn model nằm trong mục **Nâng cao** (ẩn).
- **Gộp câu:** khi có từ 2 câu chờ dịch, gộp 2–3 câu vào một lần gọi, và giữ nhịp tối đa **14 lần gọi / phút** (khóa miễn phí cho 15). Thử thật trên Chrome: thấy gộp 2 câu, tách đúng từng câu.
- **Báo chậm:** 3 trong 5 bản dịch gần nhất chậm hơn 3 s thì hiện một dòng nhỏ màu vàng dưới phụ đề trong 8 s, tối đa 3 phút một lần.
- **Không có khóa:** phụ đề tiếng gốc, ô kiểu phụ đề tự để "Tiếng gốc". Lưu khóa đúng thì tự về "Tiếng Việt".
- Cách gọi Gemini giữ như việc 06 đề xuất (3 câu ngữ cảnh, trả một lần, không gửi bản thứ hai).

## Đã chạy thử thật
| Việc | Kết quả |
| --- | --- |
| Build Release + test tự động | Build qua, **83/83 test qua** (66 cũ + 17 mới: tách câu gộp, tự đổi model khi 404 / 503 / 429 theo ngày, 429 theo phút không đổi model, lời báo lỗi, đọc thân lỗi Google, gộp câu, giữ nhịp, câu lẻ không bị chờ). |
| Kiểm tra khóa thật (khóa miễn phí của anh) | Lần 1 (22:21): **"Khóa dùng được ✓"** sau 8,6 s. Lần sau (22:25): Google báo hết 500 lần / ngày của model chính → app báo **"Khóa dùng được ✓, nhưng hết lượt miễn phí hôm nay…"**. Sau khi thêm "tự chuyển model khi hết lượt ngày" (22:30): **"Khóa dùng được ✓"** sau 0,8 s, app tự dùng `gemini-3.1-flash-lite`. |
| Khóa sai cố ý (không lưu) | Lần đầu app báo "Lỗi không rõ khi dịch": thân lỗi của Google với khóa sai là **mảng JSON**, bộ đọc cũ không đọc được. **Đã sửa**, thử lại: **"Khóa sai hoặc đã bị xóa. Kiểm tra lại khóa vừa dán."** sau 0,4 s. |
| Chrome phát file tiếng Nhật của bộ thử, Subio bắt tiếng Chrome, nghe SenseVoice, dịch như app (22:21) | 13 câu dịch, có lần **gộp 2 câu** (#7 + #8) tách đúng; trễ thêm của bước dịch TB 6,9 s (Google lúc đó chậm, như việc 06). Câu cuối gặp hết lượt trong ngày → lỗi này dẫn tới việc thêm "tự chuyển model khi hết lượt ngày". |
| Chrome lần 2 sau khi sửa (22:27) | **15/15 câu có bản dịch**, tự dùng `gemini-3.1-flash-lite` (model chính hết lượt ngày). Trễ thêm của bước dịch TB **3,2 s**; 6/15 câu ≤ 1,5 s (0,5–1,5 s), chậm nhất 12,5 s. Có lần gộp 2 câu (#11 + #12). Không lỗi 503 lần này. Chữ gốc vẫn hiện sau 0,6 s. |
| Mở app | Build Release, mở `Subio.exe`: chạy, phản hồi bình thường. Màn hình chính đúng thiết kế: 1 ô khóa + **Lưu** + **Lấy khóa miễn phí**, ô model đã ẩn vào **Nâng cao** (đang thu gọn), dòng "Đã có khóa…". |

## Sửa theo `phan-hoi/2026-11-20-sau-viec-07.md` (founder duyệt 22:47)
| Mục | Đã sửa | Kiểm thử |
| --- | --- | --- |
| 1. App có thể tắt đột ngột khi bấm Lưu khóa (hết 25 s kiểm tra) | `CheckKeyAsync` bắt mọi lỗi hết giờ (hạn của app lẫn của HttpClient) và trả lời. Kiro **chọn giữ khóa** và báo: "Chưa kiểm tra được: Google trả lời quá lâu hoặc đang quá tải. Khóa đã lưu, cứ thử bấm Bắt đầu." (màu vàng). Lý do: giống cách xử lý khi Google quá tải (503); khóa sai thì Google trả lời ngay (đo: 0,4 s) nên không rơi vào trường hợp này. Thêm lưới an toàn trong `OnSaveKey`: lỗi lạ nào cũng chỉ hiện thành dòng báo, không làm tắt app. | Test mới: bộ dịch treo + hạn 200 ms → trả lời, không ném lỗi; hết giờ kiểu HttpClient → trả lời như vậy. |
| 2. Lời báo sai sau khi cả hai model hết lượt ngày | `AutoGeminiTranslator` nhớ lý do bỏ model; còn model nào bị bỏ vì hết lượt ngày thì mọi câu sau đều báo "Hết lượt miễn phí hôm nay…" (không còn "khóa không dùng được model nào"). | Test mới: cả hai model hết lượt, gọi 3 câu liền → cả 3 đều báo hết lượt hôm nay; kiểm tra khóa → "Khóa dùng được ✓, nhưng hết lượt miễn phí hôm nay…". |
| Ghi chú: model hết lượt chỉ thử lại khi mở lại app | Ghi vào README, phần hỏi đáp. | – |

Sau khi sửa: build Release qua, **85/85 test qua** (thêm 2), mở `Subio.exe` chạy bình thường. Chưa gọi lại Google (không cần: hai lỗi này kiểm bằng test, và khóa của anh đang hết lượt model chính).

**Sự cố commit:** lúc 22:56 một script cũ của Kiro (từ việc 03, trùng tên file) chạy nhầm. Nó commit đúng code của 2 mục sửa nhưng với **tên commit sai** ("Việc 03: đưa cấu hình Mốc 2 vào app…", commit `ac8054b`) và đã đẩy lên nhánh. Nội dung code đúng. Kiro không sửa tên vì phải ghi đè lịch sử đã đẩy (force push). Commit kế tiếp ghi rõ việc này. Nếu anh muốn sửa tên commit thì báo Kiro.

## Chưa kiểm tra (Kiro không bấm được giao diện)
- Bấm nút Lưu thật trong app, nút "Lấy khóa miễn phí" + cửa sổ hướng dẫn, mục Nâng cao, dòng báo chậm trên phụ đề, tự để "Tiếng gốc" khi chưa có khóa. Phần lõi đã chạy thật qua công cụ đo; phần giao diện **nhờ anh test** theo các bước dưới.
- Chưa test khóa trả phí (anh chưa nạp tiền, đúng ý anh).

## Các bước founder test (khoảng 10 phút)
Chuẩn bị: đóng Subio đang mở (nếu có). Mở PowerShell trong thư mục `subio`, chạy `dotnet build -c Release`, rồi mở `src\Subio.App\bin\Release\net8.0-windows\Subio.exe`.

1. **Màn hình chính gọn:** thấy 1 ô "Khóa Gemini" + nút **Lưu** + nút **Lấy khóa miễn phí**; không còn ô chọn model. Bấm **Nâng cao** → thấy ô "Model dịch: Tự động (khuyên dùng)", nút Xóa khóa, Mở thư mục log.
2. **Không có khóa:** trong Nâng cao bấm **Xóa khóa** → ô "Phụ đề hiện bằng" tự về **Tiếng gốc**, dòng dưới ô khóa ghi "Chưa có khóa…".
3. **Lấy khóa miễn phí:** bấm nút → trình duyệt mở trang Google AI Studio + cửa sổ hướng dẫn 3 bước. Đọc xem có dễ hiểu không. (Anh dùng lại khóa cũ cũng được.)
4. **Khóa sai:** dán chữ bất kỳ (ví dụ `abc123`) → **Lưu** → phải thấy dòng đỏ "Khóa sai hoặc đã bị xóa…" và "Khóa chưa được lưu".
5. **Khóa đúng:** dán khóa thật → **Lưu** → dòng xanh **"Khóa dùng được ✓"** (tối nay có thể kèm "…nhưng hết lượt miễn phí hôm nay" nếu cả hai model đã hết) → ô "Phụ đề hiện bằng" tự về **Tiếng Việt**.
6. **Dịch thật:** mở một video tiếng Nhật / Anh trên YouTube (Chrome), chọn ngôn ngữ video, chọn Chrome, **Bắt đầu**. Chữ gốc hiện sau khoảng 1 s, chữ Việt thay vào sau. Đổi kiểu phụ đề bằng **Ctrl+Alt+M**.
7. **Báo chậm:** nếu bản dịch về chậm vài lần liền, dưới phụ đề hiện dòng vàng "Khóa miễn phí của Google đang đông, bản dịch có thể chậm vài giây." rồi tự tắt sau 8 s.
8. Bấm **Mở Subio** trên thanh phụ đề → **Dừng**. Dòng dưới cùng ghi trễ trung bình của bước dịch. Nếu được, gửi Claude file log mới nhất (Nâng cao → Mở thư mục log).

## Thay đổi đáng chú ý (để Claude xem)
- `AutoGeminiTranslator` (mới): thứ tự `gemini-3.5-flash-lite` → `gemini-3.1-flash-lite`; 404 hoặc 429 theo ngày → bỏ model; 503 → thử lại 1 lần sau 1 s rồi thử model sau; 429 theo phút / sai khóa → báo lên.
- `GeminiErrors.Explain` / `CheckKeyAsync`: lời báo tiếng Việt; phân loại theo lý do Google trả (`API_KEY_INVALID`, `… per day`).
- `GeminiClient.ErrorMessage`: đọc được thân lỗi dạng mảng, lấy kèm `status`, `reason`, `quotaId`.
- `TranslationQueue`: gộp 1–3 câu, tối đa 2 lần gọi cùng lúc, ≤ 14 lần / phút; Gemini trả sai định dạng đánh số thì dịch lại từng câu.
- `ITranslator.TranslateBatchAsync`; câu lệnh gộp đánh số `1. …`; một câu vẫn dùng đúng câu lệnh cũ.
- Cài đặt mới `TranslationModelChoice` (mặc định `auto`); ô cũ `TranslationModel` của Mốc 3 bỏ qua.
- Công cụ: `Subio.Probe key-check [sai] [--loi]`.

## Credit đã dùng
Kiro không xem được số credit. Anh xem ở trang Usage của Kiro.
