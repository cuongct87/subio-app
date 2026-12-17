# Phản hồi của Claude – Làm hết một lượt, ra MỘT bản hoàn chỉnh (21/11/2026, 15:18)

Founder: **không làm nhỏ giọt nữa.** Làm hết mọi việc còn lại **ngay trong lượt này**, ra **một bản zip hoàn chỉnh duy nhất**. Founder test một lần, gom tất cả lỗi, sửa một lượt. Không hỏi giữa chừng: tự quyết hợp lý, ghi lý do vào báo cáo.

## A. Sửa từ lần test bản f của founder (video 15:14)
Founder chọn Nâng cao → Màu: **Vàng** nhưng phụ đề vẫn **trắng**. Màn hình cho thấy:
- Dòng trạng thái: *"Không bắt đầu được: The process cannot access the file … because it is being used by another process"* → **có 2 Subio chạy cùng lúc** (bản cũ / bản Kiro chạy thử còn chạy ngầm), bản mới không bắt đầu được, phụ đề trắng là của Subio cũ.
- Danh sách app hiện chính **"Subio – PID 3080 – đang im"**.

Làm:
1. **Chỉ một Subio chạy**: mở thêm lần nữa → đưa cửa sổ Subio đang chạy lên trước rồi thoát, không mở bản thứ hai (Mutex + gửi tín hiệu). Có test.
2. **Bỏ chính Subio khỏi danh sách app** và khỏi chế độ tự động.
3. **Lỗi file đang bị dùng** (bộ nhớ / log): không được làm hỏng việc bắt đầu – mở file chung đọc / ghi an toàn hoặc dùng file khác; nếu vẫn lỗi thì báo **tiếng Việt dễ hiểu** ("Có một Subio khác đang chạy. Tắt bớt rồi thử lại."). **Mọi lời báo lỗi cho khách đều bằng tiếng Việt**, chi tiết kỹ thuật chỉ ghi log.
4. Kiểm tra lại: đổi Màu / Kiểu / Cỡ chữ trong Nâng cao thì phụ đề **đổi ngay** (chụp ảnh chữ Vàng trên video nền sáng).
5. **Màu chữ "Tự động" – mặc định mới** (founder: chữ trắng trơn mất chữ trên nền sáng, video tiếng Nhật N5–N3 nền kem): Subio xem độ sáng **vùng hình ngay sau phụ đề** 2–3 lần / giây (chụp vùng đó, loại chính cửa sổ phụ đề khỏi ảnh chụp – ví dụ `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)`), nền sáng → **chữ đậm (đen / xanh đậm)**, nền tối → **chữ trắng**. Vẫn **chỉ có chữ** (không khung, không viền) như founder muốn. Đổi mượt, không nhấp nháy (có độ trễ / ngưỡng kép). Màu cố định Trắng / Vàng vẫn chọn tay được. Ảnh chụp trên nền sáng + nền tối.

## B. Việc 12 – làm luôn trong lượt này (không để sang Chủ nhật / thứ Hai)
Theo `giao-viec/viec-12-dich-nhap-tren-may.md` (kể cả các mục thêm và điều kiện 4 GB / RAM ≤ ~3 GB). **Nếu đạt điều kiện thì đưa luôn vào app** với ô "Dịch nháp tức thì" trong Nâng cao. Vì founder muốn **một bản duy nhất**: đưa vào **cùng nhánh `poc/tu-dong`, cùng zip** (không làm zip riêng nữa), ô này **mặc định TẮT** để không ảnh hưởng phần đã chạy ổn; founder bật lên để so. Không đạt thì chỉ báo cáo.

## C. Ra bản hoàn chỉnh
- Một zip duy nhất, tag `dungthu-hoanchinh-<ngày>`, Pre-release.
- Báo cáo `bao-cao/YYYY-MM-DD-ban-hoan-chinh.md` thay cho tổng kết cũ: link zip, **danh sách kiểm tra cho founder (checklist từng tính năng, có ô ✓ / ✗ để founder ghi lỗi)**, những gì chưa làm được và vì sao, bảng đo trễ mới nhất.
- Trước khi đóng gói: **tự chạy bản zip một lượt** trên laptop (YouTube Chrome + Media Player, tiếng Anh + tiếng Nhật), đảm bảo không còn lỗi rõ ràng. **Tắt hết Subio chạy thử** khi xong, để máy founder chỉ còn bản mới.
- Xong phần nào push phần đó. Không gộp vào `main`. Xong thì **dừng hẳn**, chờ founder gửi danh sách lỗi.
