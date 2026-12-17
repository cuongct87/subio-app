# Bản hoàn chỉnh để founder test (21/11/2026)

Thay cho `bao-cao/2026-11-21-tong-ket-cho-founder-test.md`. Làm theo `phan-hoi/2026-11-21-ban-hoan-chinh-mot-luot.md` (15:18).

## Tải bản test

- **Zip duy nhất:** https://github.com/cuongct87/subio/releases/tag/dungthu-hoanchinh-20261121
- File `Subio-dungthu-20261121-259a642.zip` (113,0 MB), dựng từ nhánh `poc/tu-dong` commit `259a642`. Gồm mọi việc: 10, 10b, 11, 13, 14, bản f, và phần sửa trong phản hồi 15:18.
- Cài: giải nén → chạy `vc_redist.x64.exe` một lần → bấm đúp `Subio\Subio.exe`. Nếu Windows hiện "Windows đã bảo vệ máy tính" thì bấm **Thông tin thêm → Vẫn chạy**.
- **Không cần tự tắt bản cũ nữa.** Bản này thấy Subio cũ đang chạy thì hỏi "Tắt Subio kia để dùng bản này?". Bấm **Yes**.
- Máy founder lúc này **không còn Subio nào chạy**. Lúc 15:43, trên máy có **hai Subio bản f** cùng chạy (PID 3080 và 21628, cùng từ thư mục `Desktop\Subio-dungthu-20261121-7d24b52`). Đó là nguyên nhân lỗi founder thấy lúc 15:14. Kiro đã cho bản mới tắt chúng (đúng bước hỏi ở trên), và đã tắt luôn bản chạy thử của Kiro.

## Đã sửa trong lượt này

| Mục | Đã làm | Kiểm tra |
| --- | --- | --- |
| A1 – chỉ một Subio | Mở Subio thêm lần nữa: bản đang chạy hiện cửa sổ lên, bản mới tự thoát. Bản cũ (chưa có khóa này) đang chạy: hỏi có tắt không | Chạy thật bằng zip: lần mở thứ hai thoát sau < 8 s (mã 0), chỉ còn 1 Subio, cửa sổ bản đầu ở phía trước. Hộp hỏi hiện đúng, bấm Yes là 2 bản f bị tắt. 3 test tự động |
| A2 – bỏ Subio khỏi danh sách app | Danh sách app và chế độ tự động không nhận bất kỳ Subio nào | 6 test tự động. **Chưa nhìn bằng mắt:** script không đọc được danh sách khi cửa sổ chính thu nhỏ |
| A3 – lỗi "file đang bị dùng" | Bộ nhớ phụ đề mở chung được. Bản cũ giữ file thì vẫn chạy, chỉ là lượt đó không lưu câu mới (dòng trạng thái có ghi). Hai log độ trễ bắt đầu cùng giây không còn tranh tên. **Mọi lời báo lỗi cho khách đều bằng tiếng Việt**, chi tiết kỹ thuật ghi ở `logs\loi-YYYYMMDD.log` (Nâng cao → Mở thư mục log). Lỗi không lường trước: báo tiếng Việt, không tắt app | 6 test tự động, có thử giả lập đúng kiểu bản cũ giữ file. Các lượt chạy thật không sinh dòng nào trong log lỗi |
| A4 – đổi Màu / Kiểu / Cỡ chữ thì đổi ngay | Code đã đúng từ việc 14. Lúc 15:14 phụ đề founder thấy là của Subio cũ | Chạy thật: chọn **Vàng** trong Nâng cao khi đang phát, 3 giây sau chụp thì chữ đã vàng (ảnh dưới) |
| A5 – màu chữ **Tự động** (mặc định mới) | Đo độ sáng vùng hình sau chữ phụ đề 2,5 lần / giây. Nền sáng → chữ xanh đen, nền tối → chữ trắng. Vẫn chỉ có chữ, không khung, không viền. Đổi mượt trong 0,35 s, không nhấp nháy: có hai ngưỡng (sáng ≥ 165 mới đổi sang chữ đậm, < 125 mới về chữ trắng) và phải đo 2 lần liền. Trắng / Vàng vẫn chọn tay được. Máy nào đang để Trắng (mặc định cũ) thì tự chuyển sang Tự động | Chạy thật trên nền kem, nền xám, nền tối (ảnh dưới). 10 test tự động |
| Lỗi Kiro tìm thêm khi chạy thử | Ở chế độ tự động, dòng trạng thái báo nhầm "Ctrl+Alt+L / M đang bị app khác dùng" (lỗi có từ việc 11: cửa sổ phụ đề chưa hiện nên chưa đăng ký phím). Giờ Subio giữ phím ngay từ lúc mở | Chạy thật: Subio giữ đủ Ctrl+Alt+L / M / S, dòng trạng thái hết báo nhầm |

### Kiro đã tự quyết

1. **Không giấu phụ đề khỏi ảnh chụp màn hình** (cách `SetWindowDisplayAffinity` phản hồi gợi ý). Nếu giấu, founder quay màn hình để báo lỗi sẽ không thấy phụ đề, và khách chia sẻ màn hình cũng không thấy. Thay vào đó, Subio đo luôn vùng có chữ của mình. Chữ trơn chỉ chiếm phần nhỏ vùng đo nên làm lệch số đo vài chục đơn vị, vẫn xa hai ngưỡng; có test cho cả 4 trường hợp. Lượt chạy thử đầu đo dải hình ngay trên phụ đề, nhưng khi phụ đề vắt qua mép dưới video thì đo sai chỗ, nên Kiro đổi sang đo đúng vùng sau chữ.
2. **Chữ đậm là xanh đen `#0B1A33`.** Dòng chữ gốc nhỏ ở chế độ Song ngữ đổi sang nâu đậm khi nền sáng. Với kiểu "Chữ viền đen" mà đang chữ đậm thì viền đổi sang trắng.
3. **Nền mờ / Nền đen thì Tự động luôn là chữ trắng** (sau chữ đã có nền tối), khỏi đo.
4. **Thấy Subio cũ thì hỏi trước rồi mới tắt**, không tắt ngầm.

## B. Việc 12 – dịch nháp trên máy: **không đưa vào app**

Đã đo xong trước đây (báo cáo `bao-cao/2026-11-21-dich-tren-may.md`, nay chép cả sang nhánh này). Điều kiện 1 không đạt cho ứng viên nào:
- **Opus-MT** (29 ms / câu, nhanh nhất): model ghi Apache 2.0, nhưng dữ liệu huấn luyện (Tatoeba-Challenge) là **CC-BY-NC-SA**, tức phi thương mại.
- **M2M100**: chưa xác minh được điều khoản dữ liệu.

Chất lượng cũng chưa đạt 4/5 câu cho mọi tiếng (tiếng Anh 3/5). Theo luật founder đặt ("không đạt thì chỉ báo cáo"), ô "Dịch nháp tức thì" **không có** trong bản này.

## Ảnh màu chữ Tự động (chụp thật từ bản zip)

Nền kem sáng → chữ xanh đen:

![Nền sáng, chữ đậm](anh/2026-11-21-hoanchinh-tudong-nen-sang.png)

Nền tối → chữ trắng (lúc chụp, cửa sổ Kiro nền tối đang nằm sau phụ đề):

![Nền tối, chữ trắng](anh/2026-11-21-hoanchinh-tudong-nen-toi.png)

Windows Media Player (nền tối) → chữ trắng:

![Media Player](anh/2026-11-21-hoanchinh-media-player.png)

Chọn **Vàng** trong Nâng cao khi đang phát → đổi ngay:

![Chữ vàng](anh/2026-11-21-hoanchinh-chu-vang.png)

Ảnh nền sáng cho thấy thêm một điểm: ở Chrome cửa sổ thường, dòng dưới của phụ đề vắt qua mép dưới khung video, vì Subio đặt phụ đề theo cửa sổ Chrome chứ không thấy khung video bên trong. Cách đặt này có từ việc 11. Cách chỉnh: Ctrl+Alt+L kéo lên một chút (Subio nhớ cho lần sau), hoặc xem toàn màn hình (phím F).

## Bảng đo trễ mới nhất (chạy thật bằng bản zip `259a642`, 16:04–16:07)

Chế độ tự động, không bấm gì, xem lần đầu (bộ nhớ của các video này đã được cất đi trước khi đo), khóa ShopAIKey. Mỗi video khoảng 1–1,5 phút, nên số câu ít.

| App / video | Số câu | Chữ gốc hiện sau khi dứt câu (trung vị) | Tiếng Việt đầu tiên (trung vị / 90%) | Bản dịch chốt (trung vị / 90%) |
| --- | --- | --- | --- | --- |
| Chrome – YouTube tiếng Anh (Makeup Routine) | 11 | 0,07 s | 1,4 s / 3,9 s | 2,2 s / 3,9 s |
| Chrome – YouTube tiếng Nhật (BakaJP #3) | 17 | 0,12 s | −0,1 s / 2,1 s | 2,0 s / 2,5 s |
| Windows Media Player – file tiếng Anh `en.wav` | 8 | 0,18 s | −1,6 s / −0,3 s | 2,4 s / 4,6 s |

Số âm nghĩa là bản dịch sớm hiện **trước khi người nói dứt câu**.

Hai lượt chạy thử trước đó (15:43 và 15:51, cùng video) cho bản chốt trung vị 1,75–4,0 s. Ở 90% số câu, có lúc lên 10–17 s vì ShopAIKey trả lời chậm. Một lần trạng thái báo "Máy chủ dịch trả lời quá lâu" (15:46), câu sau dịch tiếp bình thường. Vì vậy độ trễ phụ thuộc nhiều vào tốc độ ShopAIKey lúc đó.

## Danh sách kiểm tra cho founder (ghi ✓ / ✗ và ghi chú lỗi)

Dùng khóa ShopAIKey đã lưu trên máy, chọn video không có phụ đề sẵn.

| # | Kiểm tra | ✓ / ✗ | Ghi chú |
| --- | --- | --- | --- |
| 1 | Mở `Subio.exe` của zip mới. Nếu còn Subio cũ: hiện hỏi "Tắt Subio kia…", bấm Yes thì chỉ còn bản mới | | |
| 2 | Bấm đúp `Subio.exe` lần nữa: không mở thêm bản thứ hai, cửa sổ Subio đang chạy hiện lên | | |
| 3 | Danh sách app trong cửa sổ chính không có dòng "Subio" | | |
| 4 | Chế độ Tự động: mở YouTube tiếng Anh trên Chrome, không bấm gì, 5–10 giây sau phụ đề tiếng Việt tự hiện | | |
| 5 | Chế độ "Tiếng Việt" chỉ có tiếng Việt; câu đang nói hiện chữ nhạt trước (dịch sớm) rồi thành chữ đậm / trắng | | |
| 6 | Màu **Tự động**: video nền sáng (kem / trắng) chữ xanh đen; nền tối chữ trắng; đổi mượt, không nhấp nháy | | |
| 7 | Nâng cao → Màu **Vàng** / **Trắng**: phụ đề đổi ngay. Kiểu chữ (Chữ viền đen / Nền mờ / Nền đen), Cỡ chữ (Vừa / Lớn): đổi ngay | | |
| 8 | Video tiếng Nhật (N5–N3, nền kem): phụ đề hiện, bản dịch chốt khoảng 2 giây sau khi dứt câu | | |
| 9 | Windows Media Player (mở file video / âm thanh có lời nói): phụ đề tự hiện, nằm theo cửa sổ Media Player | | |
| 10 | Ctrl+Alt+L: kéo phụ đề tới chỗ khác, Ctrl+Alt+L lần nữa để khóa. Lần sau Subio đặt đúng chỗ đó. Dòng trạng thái không còn báo "Ctrl+Alt+L đang bị app khác dùng" | | |
| 11 | Ctrl+Alt+M đổi Tiếng Việt / Tiếng gốc / Song ngữ. Ctrl+Alt+S bật / tắt tự động | | |
| 12 | Kéo cửa sổ Chrome nhỏ / to, bấm F toàn màn hình: phụ đề đi theo, cỡ chữ theo cửa sổ | | |
| 13 | Dừng video khoảng 15 giây: phụ đề tự ẩn. Phát lại: tự hiện | | |
| 14 | Xem lại đúng video vừa xem (kéo về 0:00): tiếng Việt hiện ngay đầu câu, gần như không tốn lượt dịch | | |
| 15 | Video tiếng Việt: Subio không dịch, hiện thẳng chữ nghe được | | |
| 16 | Đóng cửa sổ Subio (X): Subio xuống khay góc phải taskbar. Chuột phải: Mở Subio / Tạm tắt tự động / Thoát | | |
| 17 | Mọi lời báo lỗi (nếu có) đều bằng tiếng Việt | | |

## Chưa làm được / chưa thử, và vì sao

- **Bằng mắt, danh sách app không có Subio (mục A2):** script không đọc được danh sách khi cửa sổ chính đang thu nhỏ. Chỉ có test tự động. Founder xem ở mục 3.
- **Thời gian tắt bản cũ:** sau khi bấm Yes, hai bản f còn chạy thêm vài giây (lúc kiểm sau 6 s vẫn còn, lúc kiểm sau 14 s đã hết). Bản mới vẫn chạy bình thường.
- **Media Player:** chỉ thử Windows Media Player bản cũ (`wmplayer.exe`) với file âm thanh tiếng Anh (`en.wav`, chưa phải file video). Chưa thử app "Media Player" mới của Windows 11 và chưa thử phim có hình.
- **Tiếng Trung / Hàn:** chưa chạy thật trong lượt này (không có video thử sẵn), chỉ có test tự động.
- **Phụ đề vắt qua mép video ở Chrome cửa sổ thường:** xem mục ảnh ở trên. Kiro không đổi cách đặt vị trí (đã chốt ở việc 11 / 14).
- **Bài đo 30 phút dùng máy bình thường (việc 11 phần B):** vẫn chưa làm.

## Còn lại trên máy founder (xóa được khi không cần)

Trong `%LOCALAPPDATA%\Subio`:
- `kiro-sao-luu-hoanchinh-memory`: bộ nhớ 3 video thử. Kiro cất đi để đo "xem lần đầu"; trả lại thư mục `memory` nếu muốn.
- Các bản sao lưu cũ của Kiro: `kiro-sao-luu-viec09`, `kiro-sao-luu-viec10*`, `…13…`, `…15-memory`.
- Model việc 12: `models\dich-thu` và `venv-dich` (khoảng 2,3 GB).

## Credit

Kiro không xem được số credit. Founder xem ở trang Usage của Kiro.
