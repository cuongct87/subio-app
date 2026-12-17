# Việc 18 · Công khai mã Subio, dùng miễn phí, cấm đem bán (founder Duyệt 12/12/2026 17:20)

> **Sửa 16/12/2026 (founder Duyệt 11:55):** đổi giấy phép từ GPL-3.0 sang **PolyForm Noncommercial 1.0.0**. Lý do: GPL-3.0 vẫn cho người khác sửa rồi bán, chỉ cần mở mã; founder muốn cấm hẳn việc đem bán.

> **CHỜ — CHƯA LÀM.** Founder dặn: làm **sau khi Artio hoàn thiện xong**. Chỉ bắt đầu khi founder nhắn rõ "bắt đầu Việc 18".

**Người làm:** Kiro hoặc Gemini (Antigravity) trên laptop founder — founder chỉ định lúc giao.
**Nền:** `main` mới nhất lúc bắt đầu (hiện là `4431f08`, sau Việc 17).
**Chia 2 phần, mỗi phần một nhánh, một Pull Request vào `main`, không tự gộp:**
- **18a** – an toàn, giấy phép, README, bản cài `.exe` (nhánh `<ten-ai>/subio-18a-mo-repo`)
- **18b** – chọn ngôn ngữ dịch ra + giao diện tiếng Anh (nhánh `<ten-ai>/subio-18b-da-ngon-ngu`)

## Vì sao

- Founder không kinh doanh Subio nữa. Muốn **chia sẻ miễn phí**: ai cũng tải về cài được, ai thấy lỗi thì góp sửa cho hoàn thiện. Đồng thời kéo sao, lượt tải cho C87 Studio.
- Founder **không cho người khác lấy mã về tự phát triển rồi đem bán**. Vì vậy chọn giấy phép **PolyForm Noncommercial 1.0.0**: ai cũng được tải, dùng, sửa, chia sẻ, nhưng **chỉ cho mục đích không kinh doanh**. Ai muốn dùng để kinh doanh phải liên hệ C87 Studio xin bản quyền riêng.
- Lưu ý cách gọi: giấy phép cấm kinh doanh **không được tính là "mã nguồn mở" chuẩn (OSI)**. Trong README và bài giới thiệu, gọi là **"công khai mã nguồn, miễn phí cho mục đích không kinh doanh"** (tiếng Anh: *source-available, free for noncommercial use*), không ghi "open source".
- Hiện Subio **chỉ dịch ra tiếng Việt** (`TranslationQueue.TargetLanguage = "vi"`, câu lệnh Gemini ghi "into Vietnamese"), giao diện chỉ tiếng Việt. Muốn người nước ngoài dùng được thì phải thêm chọn ngôn ngữ đích và giao diện tiếng Anh.
- Đã có dự án gần giống (LiveCaptions-Translator, LiveTranslate). Điểm riêng của Subio: **làm cho người Việt trước**, bắt tiếng **từng app**, phụ đề chữ vàng viền đen dễ đọc. Giữ điểm riêng này.

## Phần 18a · An toàn, giấy phép, README, bản cài

1. **Quét bí mật toàn bộ lịch sử Git** bằng công cụ miễn phí (ví dụ `gitleaks detect` trên mọi nhánh và commit). Claude đã dò nhanh ngày 12/12: các chuỗi giống khóa chỉ là khóa giả trong bài test — nhưng phải quét lại bằng công cụ chuyên dụng.
   - Thấy khóa/mật khẩu thật: **dừng lại, báo founder**. Không tự viết lại lịch sử Git.
   - Rà thêm `bao-cao/`, `phan-hoi/`, `giao-viec/`, `YEU-CAU-FOUNDER.md`: không có email cá nhân, số điện thoại, số tiền thật, đường dẫn chứa thông tin riêng. Liệt kê chỗ nghi ngờ cho founder quyết.
   - **Kiểm bảo mật cả repo** bằng kỹ năng `cloudflare/security-audit-skill` (MIT, miễn phí; cách dùng và luật ở `cuongct87/ai-council` → `quyet-dinh/2026-12-12-cong-cu-kiem-bao-mat.md`). **Claude chạy** (Claude Code, có trong danh sách hỗ trợ), **2 lần**. Lỗi mức cao phải sửa trước khi công khai; lỗi mức vừa/thấp đọc lại mã xác nhận rồi mới sửa. Kết quả kiểm không đưa lên repo khi còn lỗi chưa sửa.
2. **Giấy phép:**
   - Thêm file `LICENSE` = nguyên văn **PolyForm Noncommercial 1.0.0** (https://polyformproject.org/licenses/noncommercial/1.0.0), không sửa chữ nào. Dòng đầu file thêm `Required Notice: Copyright C87 Studio` theo đúng cách PolyForm hướng dẫn.
   - Thêm `THIRD-PARTY-NOTICES.md`: từng thư viện (Whisper.net, OnnxRuntime, Silero VAD, sherpa-onnx, OpenccNetLib…) và **từng model app tải về**, kèm giấy phép và link gốc. Kiểm tra mỗi cái dùng chung được với PolyForm Noncommercial: giấy phép dễ dãi (MIT, Apache-2.0, BSD) thì được, giữ nguyên thông báo bản quyền của họ. Gặp thư viện **GPL/AGPL/LGPL**: dừng lại, báo founder, không tự thay.
   - Model có giấy phép cấm thương mại hoặc có điều kiện (ví dụ Moonshine bản tiếng Nhật, SenseVoice/FunASR): ghi rõ, và **không tải mặc định** nếu không chắc. Báo founder.
   - Ghi trong README: **tên "Subio" và logo thuộc C87 Studio**; bản sửa phát hành riêng phải đổi tên.
   - Ghi trong README một mục ngắn **"Dùng để kinh doanh"**: muốn dùng cho mục đích kinh doanh thì liên hệ C87 Studio. Chỗ liên hệ để founder điền, **không tự ghi email cá nhân**.
3. **README song ngữ** (tiếng Anh trước, tiếng Việt sau, hoặc 2 file `README.md` + `README.vi.md`):
   - Ảnh động (GIF) demo ở đầu: video có phụ đề dịch hiện lên. Quay trên laptop founder, không lộ thông tin riêng.
   - Tính năng, yêu cầu máy (Windows 10/11 bản nào), cách tải, cách lấy khóa Gemini **miễn phí** của chính người dùng.
   - Hướng dẫn qua màn hình xanh "Windows protected your PC" → **More info → Run anyway** (có hình), vì app chưa có chữ ký số.
4. **Hướng dẫn góp sửa:** `CONTRIBUTING.md` (Anh + Việt, viết cho người mới), mẫu Issue báo lỗi (`.github/ISSUE_TEMPLATE/`). Không bật thêm dịch vụ trả phí nào.
   - Ghi rõ trong `CONTRIBUTING.md` và mẫu Pull Request: người gửi mã **đồng ý cho C87 Studio dùng phần mình góp theo bất kỳ giấy phép nào, kể cả cấp bản quyền kinh doanh**. Không có câu này thì sau này C87 không cấp bản quyền kinh doanh cho cả app được.
5. **Bản cài `.exe`:**
   - Đóng gói bằng công cụ miễn phí (ví dụ Inno Setup) thành `Subio-Setup-<phiên-bản>.exe`, có biểu tượng, lối tắt Start Menu, gỡ cài đặt được. Kèm bản `.zip` chạy không cần cài.
   - **Không** đưa file model AI vào bản cài; app tự tải lần đầu như hiện tại.
   - Build trên laptop (không dùng phút GitHub Actions). Ghi lại mã SHA-256 của file.
   - Chuẩn bị sẵn bản nháp GitHub Release, **chưa công bố** — founder bấm sau.

## Phần 18b · Chọn ngôn ngữ dịch ra + giao diện tiếng Anh

> Đây là **đổi quyết định đã chốt** trong đặc tả (trước chỉ dịch ra tiếng Việt). Founder đã Duyệt đổi ngày 12/12/2026. **Không đổi kiến trúc**: vẫn WASAPI Process Loopback, Silero VAD, Whisper.net / API, dịch qua khóa của người dùng.

1. **Ô chọn ngôn ngữ dịch ra:** ít nhất Việt, Anh, Nhật, Hàn, Trung (giản thể), Indonesia, Thái, Tây Ban Nha.
   - Câu lệnh gửi Gemini nhận ngôn ngữ đích làm tham số, không đặt cứng "Vietnamese".
   - Bộ nhớ bản dịch (`SharedTranslationMemory`, `SubtitleMemory`) đã có trường `TargetLanguage`: dùng đúng, không lấy nhầm bản dịch của ngôn ngữ khác.
   - **Cổng "video tiếng Việt thì không dịch"** đổi thành **"video cùng ngôn ngữ với ngôn ngữ đích thì không dịch"**. Với người chọn tiếng Việt, hành vi phải giữ nguyên như hiện nay.
   - Người dùng cũ: mặc định vẫn là **tiếng Việt**, không tự đổi.
2. **Giao diện tiếng Anh:** tách toàn bộ chữ giao diện ra file tài nguyên, có nút đổi Việt ↔ Anh trong cài đặt. Người dùng mới: theo ngôn ngữ Windows; người dùng cũ: giữ tiếng Việt.
3. **Kiểm tra:** thêm bài test cho ngôn ngữ đích, cổng cùng ngôn ngữ, bộ nhớ theo ngôn ngữ, đổi giao diện. Chạy `dotnet test` toàn bộ. Chạy thử thật ít nhất 2 cặp: Nhật → Việt và Nhật → Anh.

## Founder làm (cuối cùng)

- Thử bản cài `.exe` trên laptop: cài, dịch 1 video, gỡ cài.
- Quyết: giữ hay tách các thư mục ghi chép nội bộ (`bao-cao/`, `phan-hoi/`, `giao-viec/`). Giữ thì thành câu chuyện "làm app không cần biết code" (hợp bài Viblo); tách thì repo gọn hơn.
- Tùy chọn: chuyển repo sang tổ chức `c87studio`.
- **Tự bấm** chuyển repo sang Công khai (Public) và công bố bản Release. AI không tự làm việc này.

## Bắt buộc

- Không thêm dịch vụ trả phí, không tạo khóa API, không đưa khóa / mật khẩu vào repo.
- Không đưa file model AI lên Git.
- Không chép mã hay câu lệnh của DramaHub hay dự án khác; học ý tưởng thì được.
- Đầu mô tả PR ghi tên model, tách rõ **đã chạy thử thật** và **chưa kiểm**. Báo cáo ngắn vào `bao-cao/YYYY-MM-DD-viec-18a.md` / `…-viec-18b.md`, ghi credit đã dùng.
