# Giao việc cho Kiro – Subio: xem lại video thì phụ đề khớp đúng lúc giọng nói (21/11/2026, founder duyệt 12:17)

Làm **sau việc 11, trước việc 12**, trên nhánh `poc/tu-dong`. Không gộp vào `main`.

## Ý founder
Lần đầu xem thì chấp nhận phụ đề trễ (chờ dịch). App **lưu lại**; **lần sau xem lại** cùng video thì tiếng Việt phải **hiện đúng lúc người nói**, không trễ, không tốn API. (Người học xem đi xem lại cùng một bài.)

## Hiện trạng (Claude đọc code)
`SubtitleMemory` lưu câu gốc + câu Việt theo video (tiêu đề cửa sổ), xem lại thì **khớp sau khi chốt câu** (≥ 90%) → không tốn API nhưng vẫn trễ ~0,5–1 s (chờ nghe xong câu + chốt).

## Làm – "đi theo kịch bản"
1. **Lưu thứ tự:** bộ nhớ của mỗi video giữ **chuỗi câu theo thứ tự** (số thứ tự, độ dài lời nói, khoảng lặng trước câu nếu có). Giữ tương thích với file bộ nhớ cũ (thiếu thứ tự thì dùng thứ tự dòng trong file).
2. **Dò vị trí:** khi xem lại, khớp 1–2 câu đầu nghe được (chữ tạm hoặc chốt) với chuỗi đã lưu → biết đang ở câu thứ mấy.
3. **Hiện sớm:** khi đã biết vị trí, **vừa có tiếng người nói bắt đầu** (Silero VAD báo bắt đầu lời) thì **hiện ngay câu tiếng Việt kế tiếp** đã lưu. Khi chữ tạm / chốt về: khớp thì giữ nguyên; **không khớp** (khách tua, bỏ đoạn, video khác giống tên) → ẩn câu đoán sai ngay, dò lại vị trí, quay về cách thường (dịch / tra bộ nhớ). 2 lần đoán sai liền → tắt "đi theo kịch bản" tới khi dò lại chắc chắn.
4. Câu mới chưa có trong bộ nhớ (đoạn video lần trước chưa xem) → dịch như thường rồi **chèn vào đúng chỗ** trong chuỗi.
5. Không gọi API cho câu đã có. Có ô bật / tắt trong Nâng cao (mặc định bật).
6. **Đo:** cùng video tiếng Anh founder dùng ("Learn English with My Everyday Makeup Routine | Slow British English") và 1 video tiếng Nhật: lượt 1 xem 3–5 phút, lượt 2 xem lại đoạn đó → thời gian từ lúc người nói bắt đầu câu đến lúc tiếng Việt hiện (trung vị, 90%), % câu hiện đúng, % câu đoán sai; thử tua giữa chừng ở lượt 2. Ảnh / bảng vào báo cáo.
7. Test tự động cho dò vị trí, đoán sai, tua, chèn câu mới.
