# Tổng kết để founder test Chủ nhật 22/11 + thứ Hai 23/11

> **Đã có bản mới thay cho file này:** `bao-cao/2026-11-21-ban-hoan-chinh.md`, zip `dungthu-hoanchinh-20261121`. Phần dưới giữ lại để tra cứu.

## Tải bản test

- **Zip bản f (10b + 11 + 13 + 14 + 3 câu trả lời của founder) – bản để test:** https://github.com/cuongct87/subio/releases/tag/dungthu-20261121f
- File `Subio-dungthu-20261121-7d24b52.zip` (113,0 MB), dựng từ nhánh `poc/tu-dong` commit `7d24b52`.
- **Bản f chỉ khác `…e` ở mục 1** (câu hỏi 1 bên dưới): tiếng Nhật / Trung / Hàn **không còn** gộp mẩu câu cụt theo trợ từ cuối câu (て / で / が / は…), để bản dịch tiếng Nhật về nhanh lại. Tiếng Anh vẫn gộp như cũ. Mục 2 (mở cùng Windows) và mục 3 (dịch sớm) founder chọn giữ nguyên nên không đổi code.
- Các bản cũ (`dungthu-20261121`, `…b`, `…c`, `…d`, `…e`) vẫn giữ; `…d` là bản trước việc 14 (còn khung đen). Giải nén → chạy `vc_redist.x64.exe` một lần → bấm đúp `Subio\Subio.exe` → nếu Windows hiện "Windows đã bảo vệ máy tính" thì bấm **Thông tin thêm → Vẫn chạy**.
- Nên **tắt các Subio cũ** trước (kể cả bản đang chạy nền ở khay hệ thống), để phím tắt Ctrl+Alt+L / M / S không bị bản cũ giữ.

## Các bước test (khoảng 10 phút)

Chỉ dùng **khóa ShopAIKey** (đã lưu sẵn trên máy, ô khóa sẽ hiện `sk-4d…U8uB (đã lưu – ShopAIKey)`). Chọn **video không có phụ đề sẵn**.

1. **Mở Subio** (lần đầu app hỏi "Mở Subio cùng Windows?", chọn tùy ý). Ô **Tự động** đã bật.
2. **Lượt 1 – xem lần đầu (3–5 phút):** mở video YouTube trên Chrome, cho phát. **Không bấm gì trong Subio.**
   - Sau khoảng 5–10 giây, phụ đề tiếng Việt **tự hiện**, nằm giữa sát đáy cửa sổ Chrome.
   - Chế độ "Tiếng Việt" **chỉ có tiếng Việt**, không còn chữ tiếng Anh in nghiêng.
   - Video tiếng Anh: một nửa số câu có tiếng Việt hiện **trước khi người nói dứt câu** (dịch sớm, chữ nhạt rồi thành chữ trắng).
3. **Thử khung video:** kéo cửa sổ Chrome nhỏ lại / phóng to / bấm **F** (toàn màn hình): phụ đề đi theo, cỡ chữ to nhỏ theo cửa sổ.
   Phụ đề lệch khung video YouTube? Bấm **Ctrl+Alt+L**, kéo phụ đề vào khung video, bấm **Ctrl+Alt+L** lần nữa. Lần sau Subio đặt đúng chỗ đó.
4. **Dừng video** (phím K) khoảng 15 giây: phụ đề tự ẩn. Phát lại: tự hiện.
5. **Lượt 2 – xem lại đúng đoạn vừa xem** (kéo thanh thời gian về 0:00): tiếng Việt hiện ngay **đầu câu** (khoảng 1 giây sau khi người bắt đầu nói, thường trước khi người đó nói xong), không tốn lượt dịch (việc 13). Kiro đo: tiếng Anh xem lại chỉ 4 lần gọi API, so với 40 lần ở lượt đầu.
   Thử tua tới giữa video: Subio tự dò lại, sau 1–2 câu lại theo kịp. Câu rất ngắn ("So.", "Okay.") thì hiện sau khi nói xong khoảng 1 giây.
6. **Đóng cửa sổ Subio** (dấu X): Subio xuống **góc phải thanh taskbar**. Bấm chuột phải biểu tượng: Mở Subio / Tạm tắt tự động / Thoát. **Ctrl+Alt+S** bật / tắt tự động.
7. Muốn xem số liệu: mục **Nâng cao → Mở thư mục log**.

## Đã xong hôm nay

| Việc | Nội dung | Báo cáo |
| --- | --- | --- |
| 10 | Khung phụ đề không còn bị co thành một đường dọc; ô khóa che bớt; lỗi tạm của shop không báo nhầm "khóa sai" | `bao-cao/2026-11-21-sua-khung-phu-de.md` |
| 10b | Chế độ Tiếng Việt chỉ hiện tiếng Việt, dịch sớm, gộp mẩu câu cụt, giữ câu đủ lâu để đọc | `bao-cao/2026-11-21-viec-10b.md` |
| 11 | Chế độ tự động, phụ đề bám cửa sổ video, chạy nền ở khay hệ thống, video tiếng Việt không dịch | `bao-cao/2026-11-21-che-do-tu-dong.md` |
| 13 | Xem lại video: tiếng Việt hiện đúng lúc nói | `bao-cao/2026-11-21-xem-lai-khop-giong.md` |
| 14 | Phụ đề không khung, chữ trắng trơn, nhỏ hơn (75%), nằm thấp hơn; Nâng cao có Kiểu chữ / Màu / Cỡ chữ | mục "Việc 14" ngay dưới |
| f | Tiếng Nhật / Trung / Hàn bỏ gộp theo trợ từ cuối câu (tiếng Anh giữ) | mục "Bản f" ngay dưới |
| 12 | Nghiên cứu dịch nháp trên máy (nhánh `poc/dich-tren-may`, **không** có trong zip). Kết luận: chưa đưa vào app (giấy phép dữ liệu huấn luyện Opus-MT không cho dùng thương mại, chất lượng tiếng Anh 3/5) | `bao-cao/2026-11-21-dich-tren-may.md` (nhánh `poc/dich-tren-may`) |

## Bản f – đo lại tiếng Nhật

Đo bằng bản build trên máy, cùng video BakaJP như lần đo việc 10b, chế độ tự động, xem lần đầu (đã cất bộ nhớ video trước khi đo), khoảng 3 phút, khóa ShopAIKey. Đây là lần chạy thật trên máy, 33 câu có tiếng Việt hiện, 32 lần gọi API.

| Bản dịch chốt tiếng Nhật, tính từ lúc dứt câu | Trung vị | 90% số câu dưới |
| --- | --- | --- |
| Trước việc 10b (zip `0ade01b`) | 1,7 s | 2,9 s |
| Sau việc 10b (bản `…e`) | 2,4 s | 6,0 s |
| **Bản f** | **2,0 s** | **5,0 s** |

Tiếng Việt đầu tiên (kể cả dịch sớm) ở bản f: trung vị 1,6 s, 90% 4,2 s.

Nhanh hơn `…e` khoảng 0,4 s nhưng chưa về hẳn 1,7 s. Kiro đoán phần chênh còn lại do tốc độ ShopAIKey lúc đo (sáng nay shop nhiều lần chậm) và việc 10b gộp tối đa 3 câu một lần gọi; chưa tách riêng để kiểm. Chỉ đo một lượt nên chưa biết số này dao động bao nhiêu. Test tự động: 240/240 đạt, có test mới cho câu tiếng Nhật / Trung / Hàn kết thúc bằng trợ từ (không còn bị coi là mẩu cụt) và tiếng Anh (vẫn gộp).

## Việc 14 – kiểu chữ phụ đề (ảnh)

Mặc định **chữ trắng trơn, nhỏ, không khung**:

![Chữ trơn mặc định](anh/2026-11-21-viec14-chu-tron.png)

Tùy chọn **Chữ viền đen** (Nâng cao → Kiểu chữ), video sáng:

![Chữ viền đen, video sáng](anh/2026-11-21-viec14-chu-vien-video-sang.png)

Chữ viền đen trên video thứ hai (BakaJP #3). Video này **có sẵn phụ đề in trong hình** (chữ Nhật + Việt to ở giữa), phụ đề Subio nằm đè lên. Với video như vậy khách kéo phụ đề Subio lên chỗ khác (Ctrl+Alt+L) – Subio nhớ cho lần sau:

![Chữ viền đen, video có phụ đề in sẵn](anh/2026-11-21-viec14-chu-vien-video-co-phu-de-san.png)

Chưa có ảnh **toàn màn hình**: script bấm phím F nhưng Chrome không nhận (cửa sổ khác đang giữ bàn phím). Lúc toàn màn hình chữ to hơn khoảng 20% (việc 11), cùng kiểu chữ.

Thêm bước test: ở bước 3, mở **Nâng cao → Kiểu chữ** đổi thử Chữ viền đen / Nền mờ / Nền đen, Màu Vàng, Cỡ chữ Vừa / Lớn – phụ đề đổi ngay.

## Chưa làm được / chưa thử và vì sao

- **VLC / Media Player:** máy không có VLC nên chưa thử phụ đề bám cửa sổ VLC; chỉ có test tự động.
- **Bài đo 30 phút dùng máy bình thường (việc 11, phần B):** chưa làm. Máy đang được dùng cùng lúc nên các lượt đo dài hay bị ngắt; Kiro ưu tiên làm xong và đóng gói zip.
- **Chưa bấm thử bằng tay:** khay hệ thống, hộp hỏi "Mở cùng Windows", Ctrl+Alt+S, kéo và nhớ vị trí phụ đề. Phần lõi có test, bản build chạy được; founder thử ở bước 3 và 6 phía trên.
- **Tiếng Nhật:** bản f đã bỏ gộp theo trợ từ, bản chốt nhanh lại 2,4 → 2,0 s nhưng chưa về 1,7 s (xem mục "Bản f"). Chưa đo lại tiếng Trung / Hàn (không có video thử sẵn).
- **ShopAIKey** sáng nay nhiều lần chậm (quá 20 s) và có 1 lần trả "giới hạn số lần gọi" (429) khi dịch sớm gọi dồn. App báo rõ và câu sau dịch tiếp.

## Kiro đã tự quyết (founder nghỉ, không có ai trả lời)

1. **Việc 13 – không đoán câu lúc mới có tiếng, chờ chữ tạm đầu tiên.** Đoán ngay lúc bắt đầu nói sai quá nhiều (tiếng Anh 30 sai / 5 đúng trong 4 phút), câu sai hiện rồi biến mất làm rối mắt. Chờ chữ tạm chậm hơn ~1 giây nhưng gần như không hiện sai, vẫn sớm hơn chờ chốt câu 2–3 giây.
2. **Bấm Dừng khi đang Tự động** thì Subio không bắt lại app đó cho tới khi app đó im tiếng (trước đó vừa Dừng là tự nghe lại → khách không dừng được).
3. **Tự động bắt đầu thì thu nhỏ cửa sổ chính** (trước đó cửa sổ chính che video), trừ khi khách đang gõ khóa.
4. **Việc 13 không lưu thêm độ dài lời nói / khoảng lặng** vào file bộ nhớ (việc giao ghi "nếu có"): cách dò vị trí hiện tại không cần, và giữ nguyên định dạng file thì bản cũ / mới đọc chung được.
5. **Dịch sớm bật với khóa shop, tắt với khóa Google** (bản miễn phí 15 lần / phút không đủ). Có ô "Dịch sớm" trong Nâng cao để đổi.
6. **Video tiếng Việt không dịch**: nhận ra bằng dấu tiếng Việt trong chữ nghe được (≥ 30% số từ). Không gọi API, không tốn khóa.

## Câu hỏi cần founder quyết

Ba câu hỏi trước đã được founder trả lời (`phan-hoi/2026-11-21-tra-loi-3-cau-hoi.md`, 14:45):

1. Tiếng Nhật / Trung / Hàn bỏ gộp theo trợ từ, tiếng Anh giữ → **đã làm trong bản f**.
2. Mở cùng Windows: giữ **mặc định tắt, hỏi một lần** → không đổi.
3. Dịch sớm: giữ **bật với khóa shop, tắt với khóa Google miễn phí** → không đổi.

Không có câu hỏi mới. Kiro dừng ở bản f, chưa làm việc 12, không đo gì thêm trong lúc founder test.

## Credit

Kiro không xem được số credit. Founder xem ở trang Usage của Kiro.
