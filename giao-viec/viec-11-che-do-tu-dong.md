# Giao việc cho Kiro – Subio: Chế độ tự động + phụ đề bám theo khung video (21/11/2026, founder duyệt 11:01)

**Làm SAU khi việc 10 xong và đã đẩy lên.** Tạo nhánh mới `poc/tu-dong` từ `poc/khoa-shop` (bản mới nhất, có việc 07–10). Không gộp vào `main`.

## Vì sao (ý founder)
Khách mở Subio rồi mở video ở bất cứ đâu (YouTube trên Chrome, VLC, Media Player…) thì **phụ đề phải tự hiện ngay**, không phải bấm "Làm mới danh sách" rồi "Bắt đầu"; tắt video không phải quay lại app bấm "Dừng". Phụ đề phải **canh theo khung video**: cửa sổ nhỏ thì nằm giữa đáy cửa sổ nhỏ, phóng to / toàn màn hình thì to theo.

## Phần A – Chế độ tự động (mặc định BẬT)
1. **Tự bắt app phát tiếng:** theo dõi các phiên âm thanh của Windows (đã có trong app: danh sách "đang phát"). Khi một app bắt đầu phát **tiếng người nói** liên tục (dùng Silero VAD đã có, ví dụ ≥ 2 giây có lời) → tự bắt đầu nghe app đó và hiện phụ đề.
2. **Tự dừng:** hết tiếng / dừng video khoảng **10–15 giây** → ẩn phụ đề, dừng nghe (giữ phiên ghi nhớ phụ đề để xem tiếp không tốn API). Video phát lại → tự chạy tiếp. Đóng app phát tiếng → dừng ngay.
3. **Chuyển app:** khách bật video ở app khác → tự chuyển theo. Nhiều app cùng phát: ưu tiên app có **tiếng người nói liên tục** và cửa sổ **đang ở phía trước**.
4. **Bỏ qua Subio chính nó** và các tiếng ngắn (tiếng "ting" Zalo, thông báo Windows).
5. **Chạy nền:** đóng cửa sổ chính thì Subio thu xuống **biểu tượng ở góc phải thanh taskbar** (khay hệ thống), menu: Mở Subio / Tạm tắt tự động / Thoát. Phím tắt **Ctrl+Alt+S** bật / tắt nhanh chế độ tự động.
6. **Mở cùng Windows:** một ô chọn trong Nâng cao, **mặc định TẮT**; lần đầu mở app hỏi khách một câu có / không.
7. Nút Bắt đầu / Dừng vẫn giữ (cho ai muốn tự chọn app). Ô chọn "Tự động" hiện trên màn hình chính, dễ thấy.

## Phần B – Không tốn tiền khóa của khách vô ích
8. Chỉ gửi đi dịch khi có **lời nói**; nhạc, tiếng game, tiếng nền thì không dịch.
9. Video **tiếng Việt** (nhận ra tiếng Việt) → không gọi API dịch (có thể hiện chữ gốc nếu khách chọn).
10. Báo cáo đo: để Subio chạy tự động **30 phút** với một buổi dùng máy bình thường (một video tiếng Anh, một bài nhạc, một video tiếng Việt, vài tiếng thông báo) → ghi số câu gọi API thực tế, chỉ câu từ video nước ngoài mới được gọi.

## Phần C – Phụ đề bám theo khung video
11. Lấy vị trí, kích thước **cửa sổ của app đang phát** (cửa sổ chính của tiến trình đó). Khung phụ đề nằm **giữa, sát đáy bên trong cửa sổ**, rộng ~80% cửa sổ (giới hạn tối thiểu / tối đa), **cỡ chữ theo chiều cao cửa sổ**. Cửa sổ di chuyển / đổi kích thước → phụ đề đi theo (mượt, không giật, kiểm tra vài lần mỗi giây là đủ).
12. **Toàn màn hình** (cửa sổ phủ kín màn hình): phụ đề to hơn, giữa phía dưới màn hình. Cửa sổ thu nhỏ xuống taskbar → ẩn phụ đề.
13. **Nhớ vị trí theo từng app:** khách kéo phụ đề (Ctrl+Alt+L) thì app nhớ **vị trí tương đối so với cửa sổ** của app đó (Chrome một chỗ, VLC một chỗ…), lần sau tự đặt lại. Có nút "Đặt lại vị trí phụ đề" trong Nâng cao.
14. **YouTube trên Chrome (chế độ thường):** Subio không biết khung video nằm đâu trong trang (có cột video gợi ý bên phải) nên phụ đề canh theo cửa sổ Chrome, có thể lệch. Founder chấp nhận, hướng dẫn khách khắc phục:
    - **Lần đầu** Subio chạy với Chrome / Edge / Cốc Cốc / Firefox: hiện một dòng nhắc nhỏ trên phụ đề (tự tắt sau ~10 giây, chỉ hiện 1 lần, có thể mở lại trong Giới thiệu):
      "Xem YouTube: phụ đề lệch khung video? Bấm Ctrl+Alt+L, kéo phụ đề vào khung video rồi bấm Ctrl+Alt+L lần nữa – Subio sẽ nhớ. Hoặc xem toàn màn hình (phím F) cho vừa nhất."
    - Ghi cùng nội dung vào `HUONG-DAN.txt`, README, cửa sổ Giới thiệu.
15. Hai màn hình: phụ đề nằm trên màn hình có cửa sổ app đang phát.

## Kiểm tra (bắt buộc, chụp màn hình vào `bao-cao/anh/`)
- Chrome YouTube cửa sổ nhỏ, cửa sổ to, toàn màn hình; VLC (hoặc Media Player) cửa sổ nhỏ + toàn màn hình: phụ đề đúng chỗ, có chữ tiếng Việt.
- Mở Subio → mở video → phụ đề tự hiện **không bấm gì**; dừng video 15 giây → tự ẩn; phát lại → tự hiện; chuyển sang VLC → tự theo.
- Test tự động cho phần tính vị trí / cỡ chữ / chọn app ưu tiên.

## Xong
Đóng gói zip mới bằng `tools/dong-goi.ps1`, Release Pre-release mới, báo cáo `bao-cao/YYYY-MM-DD-che-do-tu-dong.md` (đã chạy thật / chỉ test tự động, số đo phần B, ảnh, link Release, credit). Push, **không gộp**, dừng.

---
## Phần 0 (việc 10b, founder duyệt 21/11/2026 11:18 – làm TRƯỚC phần A–C, cùng một lượt với việc 11)

### Lỗi founder thấy (video tiếng Anh, khóa ShopAIKey, chế độ "Tiếng Việt")
- Khung phụ đề 2 dòng: dòng trên là câu trước (đã dịch), dòng dưới là câu đang nói **hiện tiếng Anh in nghiêng chờ bản dịch**. Người nói nhanh nên dòng dưới gần như lúc nào cũng tiếng Anh → founder thấy "chọn Tiếng Việt mà vẫn hiện tiếng Anh".
- Tiếng Việt về chậm hơn lời nói nhiều (dịch qua shop trễ thêm TB 1,5–2,1 s).
- Câu bị cắt vụn rồi dịch từng mẩu ("On YouTube and." → "Trên YouTube và"; "This is my my sex" là chữ tạm sai).
- Claude kiểm code: chờ im lặng để chốt câu đã là **500 ms** (`SpeechSegmenterOptions.MinSilenceMs`), chữ tạm 1000 ms. Trễ chủ yếu nằm ở bước dịch + cách hiện chữ.

### Làm
1. **Chế độ "Tiếng Việt" chỉ hiện tiếng Việt.** Không hiện chữ gốc nghiêng chờ dịch. Trong lúc chờ: giữ câu tiếng Việt trước, hoặc hiện "…" mờ. Chế độ **"Song ngữ"**: tiếng Việt to ở trên, chữ gốc nhỏ ở dưới. Chế độ "Tiếng gốc" giữ như cũ.
2. **Dịch sớm (rolling):** câu đang nói đã kéo dài **≥ 1,5 s** (hoặc có thêm ≥ 4–5 từ mới) → gửi **chữ tạm** đi dịch, hiện tiếng Việt tạm (màu nhạt), cập nhật **trên cùng một dòng** (không nhảy dòng). Khi chốt câu → dịch lần cuối và thay bằng bản chính (màu trắng). Mỗi câu **tối đa 2 lần dịch tạm** + 1 lần chốt; bỏ kết quả tạm về muộn hơn kết quả chốt. Hủy các yêu cầu tạm đã lỗi thời.
3. **Giới hạn chi phí / lượt:** khóa Google miễn phí (15 lần / phút) → **tắt dịch sớm** tự động, chỉ dịch khi chốt câu (như việc 07). Khóa shop / khóa trả phí → bật. Có ô bật / tắt "Dịch sớm" trong Nâng cao. Bộ nhớ phụ đề chỉ lưu bản **chốt**; câu đã có trong bộ nhớ thì không dịch sớm.
4. **Đỡ cắt vụn:** mẩu chốt quá ngắn (ví dụ < 3 từ tiếng Anh / < 4 ký tự CJK, kết thúc bằng "and / but / so / の / 그리고…") thì **ghép vào câu sau** trước khi dịch chốt, nhưng không giữ quá 2,5 s. Gửi kèm câu ngữ cảnh như cũ.
5. Giữ câu tiếng Việt chốt trên màn hình **đủ lâu để đọc** (ít nhất ~1,5 s + theo độ dài) trước khi bị câu mới đẩy lên.
6. **Đo trước / sau** (cùng video tiếng Anh founder dùng: "Learn English with My Everyday Makeup Routine | Slow British English", và 1 video tiếng Nhật), khóa ShopAIKey, 5 phút mỗi video: thời gian từ lúc người nói dứt câu đến lúc **tiếng Việt đầu tiên** hiện và đến lúc **tiếng Việt chốt** hiện (trung vị, 90%), số lần gọi API / giờ, tiền ước tính / giờ. Ghi bảng vào báo cáo.
7. Ảnh chụp chế độ Tiếng Việt (chỉ có tiếng Việt) và Song ngữ vào `bao-cao/anh/`.

### Thứ tự trong lượt này
1. **Đẩy hết việc 10 trước** (code, báo cáo, ảnh, Release zip) lên `poc/khoa-shop` – founder và Claude chưa thấy gì trên GitHub.
2. Tạo nhánh `poc/tu-dong` từ `poc/khoa-shop` → làm **Phần 0 (10b)**, commit + push + báo cáo ngắn `bao-cao/YYYY-MM-DD-viec-10b.md`.
3. Làm **Phần A–C (việc 11)** trên cùng nhánh.
4. Đóng gói **một** zip cuối, Release Pre-release, báo cáo việc 11. Push, không gộp, dừng.
