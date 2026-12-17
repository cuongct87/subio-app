# Việc 10 – Sửa khung phụ đề không hiện chữ (+ mục 5–7) – báo cáo

Nhánh: `poc/khoa-shop`. Không gộp vào main. Laptop founder (ASUS Vivobook X1505ZA, 1920×1080, tỷ lệ 125%), khóa ShopAIKey.

- **Release (Pre-release):** https://github.com/cuongct87/subio/releases/tag/dungthu-20261121b (tag trỏ commit `077fb48`). Bản cũ `dungthu-20261121` giữ nguyên.
- **File:** `Subio-dungthu-20261121-077fb48.zip` – **113,0 MB** (118 453 131 byte), giải nén 253 MB. Trên máy Kiro: `C:\Users\cuong\Desktop\subio\artifacts\`.

## Bảng tóm tắt mục 1–7

| Mục | Nội dung | Chạy thật bằng zip | Test tự động |
| --- | --- | --- | --- |
| 1 | Tái hiện lỗi, tìm nguyên nhân | Có (zip `4bc1b45` và bản build thường) | – |
| 2 | Khung rộng cố định, giữa dưới, thanh nút bám trên | Có (zip `0ade01b`) | 16 test (nhiều độ phân giải, 100/125/150%) |
| 3 | Ảnh có chữ tiếng Việt | Có – ảnh ở `bao-cao/anh/` | – |
| 4 | Zip mới, Release mới | Có | – |
| 5 | Ô khóa che bớt | Có: ô hiện `sk-4d…U8uB (đã lưu – ShopAIKey)` | 3 test |
| 6 | Mở lại app vẫn dịch bằng khóa shop | Có, 5 lần mở app (xem dưới) | 6 test |
| 7 | Xem lại video không tốn API | Có (trước sửa đủ 2 lượt; sau sửa 1 lượt ngắn) + đo lại trên log thật | 8 test |

Tổng test: **159/159 đạt** (120 cũ + 39 mới).

## Mục 1 – Nguyên nhân thật

Tái hiện được ngay trên laptop bằng zip `dungthu-20261121` **và cả bản build thường**. Kích thước cửa sổ đo được:
`[Subio – Phụ đề] w=2 h=1102` (điểm ảnh thật), thanh nút ở `y=68` sát mép trên. Khớp đúng mô tả của founder.

Kiro gắn đoạn ghi tạm (đã gỡ) vào sự kiện đổi `Width` và lấy dấu vết lời gọi:
`MainWindow.OnStart → SubtitleWindow.Show() → (đang tạo cửa sổ) → IsVisibleChanged → SubtitleToolbar.Show() → … → Window.WmSizeChanged → Width = 1.6`.

Tức là: thanh nút "Phụ đề | Mở Subio" gọi `Show()` **ngay trong sự kiện "khung phụ đề vừa hiện"**, lúc khung phụ đề **đang dựng dở**. Lượt dàn trang chen vào làm Windows gửi kích thước tạm ~2 điểm ảnh, WPF ghi đè `Width = 1.6`. Chữ xuống dòng từng ký tự nên `SizeToContent="Height"` kéo khung cao gần hết màn hình, đẩy thanh nút lên mép trên. Lỗi có từ Mốc 3 (khi thêm thanh nút). Mốc 1–2 chưa có thanh nút nên không bị. Không liên quan DPI, bản publish hay vị trí đã lưu.

## Mục 2 – Cách sửa

- Thanh nút **chờ khung phụ đề dựng xong** mới hiện (`Dispatcher.BeginInvoke`, mức `Loaded`).
- Khung **luôn rộng 70% vùng làm việc** của màn hình đang dùng (tối thiểu 600, tối đa 1400 điểm ảnh logic; màn hình hẹp hơn thì vừa màn hình). Nếu có gì đổi chiều rộng khác giá trị này thì đặt lại ngay. Laptop founder: 1075 điểm ảnh logic = 1344 điểm ảnh thật.
- Trần chiều cao 200 điểm ảnh logic: câu trước 1 dòng, câu hiện tại tối đa 2 dòng, dài hơn thì cắt bằng "…".
- Mở ra đặt **giữa, phía dưới** (đáy khung cách thanh taskbar 60). Vị trí / kích thước vô lý (ra ngoài màn hình, rộng sai, cao quá trần, không phải số) thì tự về mặc định. Đáy khung đứng yên, chữ dài thì khung nở lên trên.
- Thanh nút bám ngay trên mép phải khung, không ra ngoài màn hình. Đổi tỷ lệ màn hình (DPI) thì tính lại.
- Phần tính toán nằm ở `src/Subio.Core/Display/SubtitleLayout.cs` (không phụ thuộc WPF), test ở `tests/Subio.Tests/SubtitleLayoutTests.cs`.

## Mục 3 – Ảnh (zip `0ade01b`, video founder trên Chrome, chế độ Tiếng Việt)

![Phụ đề tiếng Việt](anh/2026-11-21-viec10-phu-de-tieng-viet.png)
![Phụ đề tiếng Việt 2](anh/2026-11-21-viec10-phu-de-tieng-viet-2.png)

Đo lúc chụp: `[Subio – Phụ đề] x=288 y=828 w=1344 h=118`, `[nút phụ đề] x=1393 y=779` (ngay trên mép phải khung). Dòng trên là câu trước đã dịch (tiếng Việt). Dòng dưới in nghiêng là câu đang nói chờ dịch (tiếng Anh). Việc 10b sẽ đổi để chế độ Tiếng Việt chỉ hiện tiếng Việt.

## Mục 5 – Ô khóa che bớt

Đã có khóa thì ô khóa hiện chữ xám `sk-4d…U8uB (đã lưu – ShopAIKey)` / `AIzaS…wxyz (đã lưu – Google)`: 5 ký tự đầu, 4 ký tự cuối. Khóa ngắn hơn 20 ký tự chỉ hiện 2 ký tự đầu, để phần lộ ra luôn ít hơn một nửa. Bấm vào ô hoặc dán khóa mới thì chữ che ẩn đi. Chữ che chỉ hiện trên màn hình, không ghi log. Lúc chạy zip mới, cả 3 lần mở app ô đều hiện đúng như trên.

## Mục 6 – Mở lại app vẫn dịch bằng khóa shop

**Nguyên nhân thật** khác với nghi vấn của Claude:
- Sau mỗi lần mở lại app, `key-provider.txt` vẫn ghi `shopaikey`. Đầu mỗi log đều có "dịch Gemini qua ShopAIKey". App **không quên** nơi bán.
- Log của founder lúc 10:29:45: ShopAIKey trả lỗi kiểu "khóa sai" cho **đúng một câu giữa chừng**. Câu trước (10:29:38) và câu sau (10:29:49), cùng khóa đó, vẫn dịch được. App báo "Khóa mua ở ShopAIKey sai…" và hiện nút mua khóa. Founder thấy lời báo này nên tưởng mở lại app làm mất khóa.

**Sửa** (`AutoGeminiTranslator`):
- Lỗi kiểu khóa sai của shop thì thử lại 1 lần sau 1 giây.
- Nếu vẫn lỗi, mà khóa **đã dịch được ở lượt này** và chưa lỗi liền 3 lần, thì coi là lỗi tạm của shop. Dòng trạng thái ghi "ShopAIKey tạm trả lỗi (mã …) cho câu này dù khóa vẫn dùng được", không báo khóa hỏng, không hiện nút mua.
- Lỗi ngay từ câu đầu, hoặc lỗi liền 3 lần, thì vẫn báo khóa sai như cũ. Hết tiền thì vẫn báo hết tiền.
- Khóa Google không đổi gì.
- Lời báo khóa sai giờ ghi mã lỗi gốc (ví dụ "mã 401"), để lần sau biết shop trả gì.

Sửa thêm một lỗi nhỏ thấy khi chạy: dòng nhắc "bản dịch chậm" ghi "Khóa miễn phí của Google đang đông" kể cả khi dùng khóa shop. Giờ khóa shop thì ghi "Máy chủ của ShopAIKey đang chậm…".

**Chạy thật** (tắt / mở app bằng zip, mỗi lần bấm Bắt đầu với video tiếng Anh):

| Lần | Zip | Giờ | Kết quả |
| --- | --- | --- | --- |
| 1 | `6a85ab8` | 10:57 | Dịch qua ShopAIKey, không báo lỗi khóa (shop rất chậm: nhiều câu quá 20 s) |
| 2 | `6a85ab8` | 11:00 | Dịch qua ShopAIKey, không báo lỗi khóa |
| 3 | `0ade01b` | 11:07 | 48 câu gọi API qua ShopAIKey, 3 câu từ bộ nhớ, không báo lỗi khóa, 2 câu quá giờ |
| 4 | `0ade01b` | 11:11 | Câu đầu lấy từ bộ nhớ. Lượt bị ngắt sau 7 s (xem dưới) |
| 5 | `0ade01b` | 11:15 | Câu đầu dịch ngay bằng ShopAIKey (1,7 s), không báo lỗi khóa. Lượt bị ngắt sau ~1 phút |

Lần 4 và 5 bị ngắt giữa chừng: Subio đóng không do lệnh của Kiro, và Chrome khởi động lại khoảng 11:14 (số tiến trình đổi từ 16464 sang 7904). Event Log của Windows không có lỗi nào của Subio. Có thể founder đang dùng máy lúc đó. Trong cả 5 lần, **không lần nào báo lỗi khóa**. Lỗi tạm hiếm gặp của shop (như 10:29:45) không gặp lại trong lúc đo, nên phần thử lại / lỗi tạm mới chỉ được kiểm bằng test tự động.

## Mục 7 – Xem lại video không tốn API

**Đo trước khi sửa** (zip `6a85ab8`, bộ nhớ của video này cất riêng trước khi đo, 2 lượt × 200 s liền nhau):
- Lượt 1: 54 đoạn. ShopAIKey quá giờ (> 20 s) ở phần lớn câu, chỉ 7 câu dịch được.
- Lượt 2: 52 đoạn, **12 câu lấy từ bộ nhớ**, 26 câu gọi API. Thấp vì lượt 1 lưu được ít bản dịch, chưa phải lỗi của cách khớp.

Để tách khỏi độ chậm của shop, Kiro thêm lệnh `Subio.Probe memory-replay <log lượt 1> <log lượt 2>`. Lệnh này cho mọi câu lượt 1 vào bộ nhớ (giả sử lượt 1 dịch hết), rồi tra từng câu lượt 2, không gọi API. Trên đúng 2 lượt thật ở trên:

| | Câu lượt 2 lấy được từ bộ nhớ |
| --- | --- |
| Cách khớp cũ (giống ≥ 90%) | **45/53 (85%)** |
| Cách khớp mới | **48/53 (91%)** |

Cách cũ đã trên 80%, vì SenseVoice cắt câu khá giống nhau giữa 2 lần nghe. Kiro vẫn làm các phần sửa nhỏ trong việc giao:
- Bỏ số thông báo YouTube `(1) `, `(12) `, `(99+) ` ở đầu tiêu đề tab khi nhận ra video. Số này đổi là app tưởng video khác, mở bộ nhớ mới và tốn API. `(2)` nằm giữa tên video thì giữ.
- Câu gộp 2 câu liền nhau đã lưu thì ghép 2 bản dịch cũ (ví dụ "I really enjoy writing so when I have a day off.").
- Câu mới nằm gần như nguyên vẹn trong một câu đã lưu (sai ≤ 10% ký tự, dài ≥ nửa câu cũ, ≥ 12 ký tự) thì dùng bản dịch câu cũ. Câu quá ngắn như "So." không khớp kiểu này, để tránh khớp nhầm.
- Câu đã có trong bộ nhớ thì không gửi lên API, kể cả khi gộp câu (như cũ, đã có test).

**Sau khi sửa, chạy thật** (zip `0ade01b`): lần 5 ở bảng mục 6 chạy được khoảng 1 phút, có 15 đoạn: 12 lấy từ bộ nhớ, 2 gọi API, 1 quá giờ. Chưa đo đủ 3 phút cho lượt sau sửa, vì lượt bị ngắt (xem mục 6).

## Chưa kiểm tra

- Lỗi tạm của shop (một câu bị trả "khóa sai") không gặp lại khi đo, nên phần thử lại mới chỉ kiểm bằng test tự động.
- Lượt đo mục 7 sau sửa chưa đủ 3 phút.
- Chưa thử trên máy khác, màn hình thứ hai, tỷ lệ 150% thật (chỉ có test tự động).
- Zip cuối `077fb48` chỉ khác `0ade01b` ở câu nhắc "bản dịch chậm". Kiro chưa chạy lại zip cuối với video.

## Dữ liệu của founder Kiro đã cất tạm (chưa trả lại)

- Model: `%LOCALAPPDATA%\Subio\kiro-sao-luu-viec09` (app đã tự tải lại SenseVoice và Silero vào `models`).
- Bộ nhớ phụ đề của video Makeup trước lúc đo: `%LOCALAPPDATA%\Subio\kiro-sao-luu-viec10-memory`.

## Credit

Kiro không xem được số credit. Founder xem ở trang Usage của Kiro.
