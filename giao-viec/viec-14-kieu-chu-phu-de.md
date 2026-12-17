# Giao việc cho Kiro – Subio: phụ đề không khung, chữ nhỏ hơn (21/11/2026, founder duyệt 13:35)

Làm **ngay sau việc 13, TRƯỚC khi đóng gói zip cho founder test**, trên nhánh `poc/tu-dong`. Việc nhỏ.

## Ý founder
- **Bỏ khung đen**, chỉ hiện chữ.
- **Chữ nhỏ lại một chút**: người xem cần thấy **hoạt cảnh** trong video để đoán ý câu nói, phụ đề không được che nhiều hình.

## Làm
1. **Mặc định (founder sửa 13:37): chỉ có chữ** – chữ trắng **trơn**, không khung, **không viền** (founder không muốn viền / khung chèn vào). Bỏ `Background="#B4000000"` của `Frame` ở chế độ này. Khi mở khóa vị trí (Ctrl+Alt+L) vẫn hiện viền vàng để kéo.
2. **Chữ nhỏ hơn mặc định**: hiện tại câu đang nói 30, câu trước 22 (theo cửa sổ của việc 11 có thể đã co giãn). Mặc định mới khoảng **75%** cỡ cũ (ví dụ 22 / 16 ở cửa sổ 1080p), vẫn co giãn theo cửa sổ video như việc 11; tối đa **2 dòng**; khoảng cách từ đáy khung video giữ thấp để ít che hình.
3. **Nâng cao** thêm (cho khách đổi khi chữ bị **lẫn vào hình video**):
   - **Kiểu chữ:** Chữ trơn – mặc định / Chữ viền đen / Nền mờ / Nền đen.
   - **Màu chữ:** Trắng – mặc định / Vàng.
   - **Cỡ chữ:** Nhỏ – mặc định / Vừa / Lớn.
   Lưu lựa chọn, áp dụng ngay không cần khởi động lại.
4. Dòng nhắc (chậm, khóa…) và dòng hướng dẫn YouTube theo cùng kiểu chữ khách chọn.
5. Ảnh chụp: Chữ trơn + Nhỏ (mặc định), và Chữ viền đen trên video sáng và video tối (YouTube cửa sổ thường + toàn màn hình) vào `bao-cao/anh/`. Ghi vào báo cáo tổng kết cho founder test.
