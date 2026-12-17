# Giao việc cho Kiro – Subio: sửa lỗi khung phụ đề không hiện chữ (21/11/2026, founder duyệt 10:30)

Làm trên nhánh **`poc/khoa-shop`**. Không gộp vào `main`.

## Lỗi founder gặp (bản zip `dungthu-20261121`, laptop ASUS Vivobook của founder, khóa ShopAIKey)
- Video YouTube tiếng Anh (Learn English with My Everyday Makeup Routine) và video tiếng Nhật trên Chrome. App **có nghe và có dịch** (dòng trạng thái: "7 câu gọi API, trễ TB 2148 ms"; lần trước "8 câu, 1523 ms, ước tính $0.0004").
- Nhưng **không thấy chữ phụ đề nào**. Chỉ thấy thanh nút "Phụ đề: Tiếng Việt | Mở Subio" nằm sát **mép trên** màn hình.
- Founder bấm **Ctrl+Alt+L**: viền vàng hiện ra là **một đường dọc rất mảnh** chạy từ thanh nút xuống tận đáy màn hình.
  → Cửa sổ phụ đề bị **co chiều ngang gần bằng 0** và cao gần hết màn hình (chữ xuống dòng từng ký tự nên `SizeToContent="Height"` kéo cao), vì vậy thanh nút bị đẩy lên trên cùng.
- Log của lần chạy nằm ở `C:\Users\cuong\AppData\Local\Subio\logs\latency-20261121-10*.log` (đọc trên máy, không đưa lên Git).

## Claude đã xem code (chưa tìm ra nguyên nhân – Kiro tìm)
- `SubtitleWindow.xaml` đặt `Width="960" SizeToContent="Height"`; code không thấy chỗ nào đổi `Width`. Vậy có thứ khác làm co: DPI / tỷ lệ màn hình của máy founder, cách chạy bản publish tự chứa (khác lúc chạy `dotnet run`), `AllowsTransparency` + `WS_EX_TRANSPARENT`, vị trí đã lưu, hay thay đổi ở việc 07/08 (dòng báo chậm `NoticeLine`, …). Mốc 1–3 founder test bản build thường thì phụ đề hiện bình thường.

## Làm
1. Tái hiện lỗi bằng **chính bản zip** trên laptop (giải nén chỗ khác, chạy `Subio.exe`), cùng video tiếng Anh trên. Ghi nguyên nhân thật vào báo cáo.
2. Sửa cho chắc chắn:
   - Khung phụ đề **luôn rộng cố định** khoảng 70% chiều ngang vùng làm việc của màn hình đang dùng (tối thiểu 600, tối đa 1400 điểm ảnh logic), chỉ co giãn **chiều cao** theo chữ, có giới hạn chiều cao tối đa (ví dụ 3 dòng chữ).
   - Đặt **giữa, phía dưới** màn hình khi mở; nếu vị trí / kích thước lưu trước đó nằm ngoài màn hình hoặc vô lý thì tự đưa về mặc định.
   - Thanh nút "Phụ đề | Mở Subio" luôn bám ngay trên khung phụ đề.
   - Test tự động cho phần tính kích thước / vị trí (nhiều độ phân giải, tỷ lệ 100% / 125% / 150%).
3. **Bằng chứng bắt buộc:** chạy bản zip mới trên laptop với video tiếng Anh trên, **chụp màn hình thấy chữ tiếng Việt hiện** ở dưới màn hình (lưu ảnh vào `bao-cao/anh/`, ảnh không có khóa / thông tin riêng). Chưa thấy chữ tận mắt thì **không** báo xong.
4. Đóng gói lại bằng `tools/dong-goi.ps1`, tạo Release Pre-release mới (tag `dungthu-20261121b` hoặc tương tự), giữ bản cũ. Báo cáo `bao-cao/YYYY-MM-DD-sua-khung-phu-de.md` (nguyên nhân, cách sửa, ảnh, link Release). Push, **không gộp**, dừng.

## Không làm
- Không đổi phần dịch, khóa, model.

## Thêm vào việc 10 (founder duyệt 21/11/2026, 10:43 – làm cùng một lượt)
5. **Ô khóa sau khi mở lại app:** hiện tại ô trống (chỉ có dòng chữ nhỏ "Đã có khóa…"), founder tưởng mất khóa. Sửa: khi đã có khóa thì ô hiện dạng che bớt, ví dụ `sk-4dg…U8uB (đã lưu – ShopAIKey)` / `…(đã lưu – Google)` (chỉ 4–5 ký tự đầu + 4 ký tự cuối, **không bao giờ** hiện đủ khóa, không ghi khóa vào log). Bấm vào ô để dán khóa mới thì xóa chữ che đi. Test.
6. **Mở lại app vẫn dịch bằng khóa shop:** founder có lúc thấy báo lỗi khóa sau khi tắt / mở lại app. Nghi vấn (Claude, chưa kiểm chứng): khi mở lại, app không nhớ khóa là của ShopAIKey (`key-provider.txt` / settings) nên gửi khóa shop tới Google → báo khóa sai. Kiểm tra bằng bản zip: tắt / mở lại app **3 lần**, mỗi lần bấm Bắt đầu với video tiếng Anh → phải dịch ngay bằng khóa shop, không báo lỗi khóa. Tìm nguyên nhân thật, sửa, có test.
7. **Xem lại video cũ không tốn API:** tính năng ghi nhớ phụ đề (`SubtitleMemory`, khớp theo tiêu đề cửa sổ, giống ≥ 90%) đã có từ Mốc 3. Đo thật: phát **cùng một video 2 lần** (ít nhất 3 phút), ghi số câu gọi API / số câu lấy từ bộ nhớ ở lần 2.
   - Nếu lần 2 lấy từ bộ nhớ **dưới 80%** thì sửa: khớp được khi câu bị cắt lệch (ví dụ so cả câu ghép 2 câu liền nhau, hoặc câu mới nằm trong câu cũ), bỏ phần thay đổi của tiêu đề cửa sổ như `(1)`, `(2)` số thông báo YouTube khi nhận diện video. Báo con số **trước và sau khi sửa**.
   - Không gửi lại câu đã có trong bộ nhớ lên API, kể cả khi gộp câu (việc 07).
8. Báo cáo ghi rõ từng mục 1–7: đã chạy thật hay chỉ test tự động. Đóng gói zip mới **một lần** sau khi xong hết, như mục 4.
