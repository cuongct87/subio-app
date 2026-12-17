# Việc 11 – Chế độ tự động + phụ đề bám theo khung video – báo cáo

Nhánh: `poc/tu-dong`. Không gộp vào main. Code: commit `6c237a8` (+ sửa nhỏ `342e076`).
Chạy thật trên laptop founder (ASUS Vivobook, 1920×1080, 125%), khóa ShopAIKey, Chrome YouTube (video "Learn English with My Everyday Makeup Routine").

- **Release (Pre-release):** https://github.com/cuongct87/subio/releases/tag/dungthu-20261121c (tag trỏ commit `342e076`, có cả việc 10b). Các bản cũ `dungthu-20261121` và `dungthu-20261121b` giữ nguyên.
- **Zip:** `Subio-dungthu-20261121-342e076.zip` – **113,0 MB** (118 480 218 byte), giải nén 253 MB.

## Đã làm

### Phần A – Chế độ tự động (mặc định bật)
- Ô **"Tự động (mở video là phụ đề tự hiện)"** trên màn hình chính. **Ctrl+Alt+S** bật / tắt nhanh, có dòng nhắc nhỏ trên phụ đề.
- Phần quyết định nằm ở `src/Subio.Core/Auto/AutoFollower.cs` (không phụ thuộc Windows, có test):
  - App phát tiếng **liên tục ≥ 2 giây** thì tự nghe app đó. Tiếng "ting" ngắn hơn bị bỏ.
  - **Phụ đề chỉ hiện khi nghe ra lời nói**: nhạc, tiếng game không ra chữ nên không hiện.
  - Im khoảng **10 giây** thì ẩn phụ đề. Khoảng **15 giây** thì dừng nghe nhưng vẫn giữ bộ nhớ phụ đề. Phát lại thì tự chạy tiếp. Đóng app thì dừng ngay.
  - **Chuyển app**: chuyển khi app khác phát ổn định và app đang theo đã im ≥ 3 giây, hoặc khi app khác ở phía trước mà app đang theo không còn lời. Nhiều app cùng phát thì ưu tiên app ở phía trước.
  - Bỏ qua chính Subio và các app chỉ phát tiếng thông báo (Zalo, Explorer / thông báo Windows, Teams, Slack, Discord, Telegram, Messenger, Outlook, Skype).
- **Chạy nền**: đóng cửa sổ chính thì Subio thu xuống khay hệ thống. Menu khay có: Mở Subio / Tạm tắt tự động / Thoát. Lần đầu thu xuống khay sẽ hiện một bong bóng nhắc.
- **Mở cùng Windows**: ô trong mục Nâng cao, **mặc định tắt**. Lần đầu mở app sẽ hỏi một câu có / không (mặc định Không). App ghi vào khóa Run của tài khoản Windows, chạy với `--tray`.
- Nút **Bắt đầu / Dừng** vẫn giữ. Khi khách tự chọn app, lượt đó không tự chuyển sang app khác.
- Khi tự động bắt đầu nghe, cửa sổ chính tự thu nhỏ để không che video, trừ lúc khách đang gõ khóa. Kiro thêm phần này sau lần chạy thử đầu, khi thấy cửa sổ chính đè lên video.

### Phần B – Không tốn tiền khóa vô ích
- Nhạc / tiếng nền: VAD Silero lọc mất nên không ra chữ, không gửi đi dịch.
- **Video tiếng Việt**: `VietnameseDetector` nhận ra câu tiếng Việt khi ≥ 30% số từ có dấu riêng của tiếng Việt và có ≥ 3 từ. Đa số câu gần đây là tiếng Việt thì coi cả video là tiếng Việt. Khi đó app **không gọi API**, hiện thẳng chữ nghe được, và cũng không dịch sớm.
- Lưu ý: SenseVoice không có tiếng Việt. Video tiếng Việt chỉ ra chữ đúng khi chọn ngôn ngữ "Tiếng Việt" (dùng Whisper). Ở "Tự nhận diện", SenseVoice ra chữ sai nhưng vẫn không có dấu tiếng Việt nên app vẫn có thể gửi đi dịch. Kiro chưa đo trường hợp này.

### Phần C – Phụ đề bám theo khung video
- `src/Subio.Windows/Sessions/AppWindows.cs` tìm cửa sổ chính của cây tiến trình app đang phát. App ưu tiên cửa sổ ở phía trước, rồi cửa sổ to nhất, và lấy đúng khung nhìn thấy (DWM) cùng màn hình chứa nó.
- `src/Subio.Core/Display/VideoFrameLayout.cs` (có test):
  - Khung nằm **giữa, sát đáy bên trong cửa sổ**, rộng **80%** cửa sổ (360–1400 điểm ảnh logic, không rộng hơn cửa sổ). **Cỡ chữ theo chiều cao cửa sổ** (hệ số 0,6–1,5).
  - Cửa sổ phủ kín màn hình = **toàn màn hình**: chữ to hơn 20%, giữa phía dưới màn hình.
  - Cửa sổ **thu nhỏ** hoặc quá bé thì **ẩn** phụ đề.
  - Kiểm tra 2,5 lần mỗi giây, chỉ dịch chuyển khi lệch hơn 1 điểm ảnh, nên không giật.
  - Hai màn hình: phụ đề tính theo màn hình chứa cửa sổ video.
- **Nhớ vị trí theo từng app**: khách kéo phụ đề (Ctrl+Alt+L, kéo, Ctrl+Alt+L) thì app lưu vị trí **tương đối so với cửa sổ** của app đó vào `settings.json` (theo tên exe: chrome, vlc…). Lần sau app đặt lại theo đúng tỷ lệ. Nút **"Đặt lại vị trí phụ đề"** nằm trong Nâng cao.
- **YouTube trên trình duyệt**: lần đầu chạy với Chrome / Edge / Cốc Cốc / Firefox / Opera / Brave, phụ đề hiện 10 giây (chỉ 1 lần) dòng nhắc: "Xem YouTube: phụ đề lệch khung video? Bấm Ctrl+Alt+L, kéo phụ đề vào khung video rồi bấm Ctrl+Alt+L lần nữa – Subio sẽ nhớ. Hoặc xem toàn màn hình (phím F) cho vừa nhất." Cùng nội dung có trong `HUONG-DAN.txt`, README và cửa sổ Giới thiệu.
- Không thấy cửa sổ (ví dụ app chỉ có tiếng) thì đặt theo màn hình như việc 10.

## Chạy thật (bản build `poc/tu-dong`, Kiro chỉ mở app, không bấm gì trong Subio)

| Kiểm tra | Kết quả |
| --- | --- |
| Mở Subio rồi video đang phát trên Chrome → phụ đề tự hiện, không bấm gì | **Có, sau 9 giây** (2 giây chờ tiếng ổn định + nạp model + câu đầu) |
| Chrome cửa sổ nhỏ (1000×700) | Phụ đề nằm giữa, sát đáy trong cửa sổ Chrome, chữ nhỏ hơn (ảnh 1) |
| Chrome phóng to | Phụ đề rộng 1536 điểm ảnh thật (80% của 1920), giữa, sát đáy cửa sổ (ảnh 2) |
| Toàn màn hình (phím F của YouTube) | Phụ đề cao 130 so với 108 lúc thường (chữ to hơn), đáy cách đáy màn hình 64 điểm ảnh (6%). Có số đo, **chưa có ảnh** (ảnh chụp hơi sớm, lúc Chrome chưa vào toàn màn hình) |
| Dừng video (phím K) | Phụ đề **tự ẩn sau ~12 giây** |
| Phát lại | Phụ đề **tự hiện lại sau ~8 giây** |
| Đóng Chrome | Subio dừng nghe, phụ đề ẩn |
| Chuyển sang VLC / Media Player | **Chưa thử**: máy không có VLC. Chỉ có test tự động |
| Hỏi "Mở cùng Windows" lần đầu, khay hệ thống, Ctrl+Alt+S | **Chưa thử bằng tay** (lúc đo, Kiro đặt sẵn "đã hỏi" để hộp hỏi không chặn bài thử). Chỉ có build + test |
| Kéo phụ đề rồi nhớ theo app | **Chưa thử bằng tay**. Có test phần tính vị trí tương đối |
| Phần B – đo 30 phút sử dụng bình thường | **Chưa làm** (xem dưới) |

Ảnh (không có khóa / thông tin riêng):

Ảnh 1 – Chrome cửa sổ nhỏ (1000×700). Phụ đề tự hiện, nằm giữa sát đáy cửa sổ, chữ nhỏ theo cửa sổ. Kiro đã cắt bỏ thanh tab / địa chỉ / dấu trang của Chrome vì có thông tin riêng:

![Cửa sổ nhỏ](anh/2026-11-21-viec11-cua-so-nho.png)

Ảnh 2 – Chrome phóng to:

![Phóng to](anh/2026-11-21-viec11-phong-to.png)

Số đo thật (điểm ảnh thật của màn hình), lấy bằng script thử, không bấm gì trong Subio:

| Lúc | Cửa sổ Chrome | Khung phụ đề | Thanh nút |
| --- | --- | --- | --- |
| Cửa sổ nhỏ | x=120 y=90 1000×700 | x=226 y=657 787×84 | x=774 y=608 (ngay trên mép phải khung) |
| Phóng to | 1938×1038 (gồm viền) | x=192 y=851 1536×108 | x=1489 y=802 |
| Toàn màn hình | 1920×1080 | x=192 y=886 1536×130 | x=1489 y=837 |

Lần chạy thử đầu, cửa sổ chính của Subio nằm đè lên video lúc tự động bắt đầu. Kiro đã sửa ở commit `342e076` và chạy lại để có bảng trên.

Lúc chạy thử, dòng trạng thái báo "Ctrl+Alt+L / Ctrl+Alt+M đang bị app khác dùng". Có thể bản Subio founder mở từ Desktop lúc 10:47, hoặc một bản thử trước chưa tắt hẳn, vẫn giữ các phím này. Mỗi lúc chỉ nên chạy một Subio.

## Chưa làm

- **Phần B mục 10 (đo 30 phút với video tiếng Anh, nhạc, video tiếng Việt, tiếng thông báo)**: chưa làm. Máy founder đang dùng, các lượt đo tự động hay bị ngắt, nên Kiro ưu tiên đẩy code và zip lên trước. Phần chọn app / không dịch tiếng Việt có test tự động.
- VLC / Media Player: máy không có.
- Khay hệ thống, hộp hỏi "Mở cùng Windows", Ctrl+Alt+S, kéo và nhớ vị trí: mới build và có test phần lõi, chưa bấm thử bằng tay.

## Test

**220/220 đạt** (199 cũ + 21 mới): chọn app / tự dừng / chuyển app (7), vị trí và cỡ chữ theo cửa sổ (6), nhận ra tiếng Việt (7), câu gộp ở Song ngữ (1).

## Credit

Kiro không xem được số credit. Founder xem ở trang Usage của Kiro.
