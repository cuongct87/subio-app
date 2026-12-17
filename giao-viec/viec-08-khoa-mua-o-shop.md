# Giao việc cho Kiro – Subio: dùng được khóa mua ở shop trung gian (ShopAIKey) (21/11/2026, founder duyệt)

Nhánh `poc/khoa-shop` từ `main` (đã có việc 07).

## Vì sao (ý founder)
Khách Việt thường **không biết lấy khóa Google**, không có thẻ thanh toán quốc tế; họ quen mua khóa ở shop trung gian (chuyển khoản VietQR, rẻ hơn giá gốc nhiều).
Subio phải theo thói quen đó: **khách dán khóa nào cũng chạy**, không phải chọn gì. Khi khóa của khách báo lỗi, app **gợi ý một shop quen, ổn định** để khách mua khóa khác.

## Điều đã biết (Claude đọc tài liệu shop 21/11/2026 – Kiro kiểm lại)
- Tài liệu: https://shopaikey.com/docs/google-genai , bảng giá: https://shopaikey.com/models
- Shop **không** hỗ trợ cách gọi `v1beta/interactions` mà Subio đang dùng. Shop hỗ trợ cách gọi Gemini thường:
  `POST https://api.shopaikey.com/v1beta/models/{model}:generateContent` (và `:streamGenerateContent?alt=sse`), danh sách model `GET https://api.shopaikey.com/v1beta/models`.
- Khóa gửi bằng `Authorization: Bearer <khóa>` (tài liệu cũng ghi `?key=`). **Không gửi khóa trên địa chỉ (query) nếu Bearer chạy được**, để khóa không lọt vào log.
- Có OpenAI-compatible `https://api.shopaikey.com/v1` — chỉ dùng nếu cách Gemini thường không chạy.
- Chưa biết shop có các model flash-lite Subio đang dùng không → phải hỏi danh sách model thật.

## Làm
1. **Tự nhận ra loại khóa** khi bấm Lưu: khóa Google (thường bắt đầu `AIza`) → Google như hiện tại; khóa khác → thử ShopAIKey. Không chắc thì thử lần lượt và nhớ nơi chạy được. Người dùng **không thấy** chữ "nhà cung cấp" trên màn hình chính (chỉ hiện trong mục **Nâng cao**: "Khóa của: Google / ShopAIKey", để xem và đổi tay nếu cần).
2. **Viết theo kiểu "nhiều nơi bán"**: danh sách nơi bán (tên, địa chỉ gọi, cách gửi khóa, trang mua khóa) nằm ở **một chỗ** để sau này thêm shop khác chỉ cần thêm một dòng. Không gắn chặt vào một shop.
3. **Tự chọn model cho khóa shop**: hỏi danh sách model của shop, chọn model rẻ + nhanh còn dùng được (ưu tiên giống việc 07: flash-lite trước), có tự đổi model khi 404 / 503 như việc 07. Giữ nguyên gộp câu, giữ nhịp, báo chậm, ghi nhớ phụ đề.
4. **Lời báo lỗi rõ là lỗi của khóa, không phải của app**, ví dụ: "Khóa mua ở ShopAIKey đã hết tiền hoặc bị khóa. Liên hệ nơi bán, hoặc mua khóa khác." Đọc đúng thân lỗi của shop (có thể khác Google) – có test.
5. **Gợi ý shop khi khóa lỗi** (ý founder): khi khóa sai / hết tiền / hết lượt, dưới dòng lỗi hiện nút **"Mua khóa ở <shop gợi ý>"** mở trang mua của shop đó. Tên và link shop gợi ý lấy từ danh sách ở mục 2 (founder đổi được sau, không sửa code nhiều chỗ). Hiện tại để ShopAIKey; **chưa có liên kết / hoa hồng gì**, chỉ là link mở trang. Subio không bán khóa, không giữ tiền.
6. **Công cụ đo**: thêm vào `Subio.Probe` lệnh đo tốc độ + chất lượng dịch với khóa shop trên **cùng bộ câu B3** của Mốc 3 / việc 06, so với khóa Google miễn phí (khi khóa Google có lượt lại). Ghi trễ TB, chậm nhất, số câu lỗi, tiền ước tính mỗi giờ video (theo bảng giá shop, ghi rõ tỷ giá shop đang ghi).
7. **Bảo mật**: khóa shop lưu mã hóa DPAPI như khóa Google; **không** ghi khóa vào log, báo cáo, Git. Không tự mua / nạp tiền, không tạo khóa.
8. Build Release, chạy test, cập nhật README (phần dán khóa + hỏi đáp "mua khóa ở shop"), báo cáo `bao-cao/YYYY-MM-DD-khoa-shop.md` (kèm **các bước founder test**), mở PR, **không gộp**, dừng.

## Khóa để thử
**Founder tự nạp gói nhỏ nhất** ở ShopAIKey và **tự dán khóa** vào app / công cụ đo trên laptop. Kiro không xin khóa qua chat, không ghi khóa ra file trong repo.
Chưa có khóa shop thì Kiro làm và test hết bằng phản hồi giả (test tự động), ghi rõ phần nào chưa chạy thật.

## Không làm trong việc này
- Không ký / không làm liên kết, hoa hồng, đăng nhập tài khoản shop.
- Không đổi cách gọi Google đang chạy tốt (việc 07).
- Chưa làm OpenAI / Claude qua shop.
