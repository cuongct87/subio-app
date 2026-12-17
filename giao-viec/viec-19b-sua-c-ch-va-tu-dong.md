# Việc 19b · Sửa phụ đề rác "C ch." + mức nghe "Tự động" (13/12/2026)

**Người làm:** Gemini (Antigravity), trên laptop founder.
**Nhánh:** làm tiếp trên `gemini/subio-19-tang-cuong-loi-thoai` (PR #13). **Không tự gộp `main`**.
**Đọc trước:** `giao-viec/viec-19-tang-cuong-loi-thoai.md` và `bao-cao/2026-12-13-viec-19.md`. Mọi luật của Việc 19 vẫn giữ.

## Founder thử bản Việc 19 trên phim thật (13/12, 10:00–10:10)

Claude đã đọc nhật ký `%LOCALAPPDATA%\Subio\logs` trên laptop.

- **Bật "Tăng cường lời thoại" thì khá hơn rõ:** lần 10:07 nghe được 19 đoạn, nhiều câu trọn vẹn. Trước đó (khi tắt) đa số chỉ là mẩu "あ", "ち".
- **Lỗi 1, phụ đề rác "C ch.":**
  - 09:58:26: SenseVoice nghe ra mẩu 1 chữ `ち`. Mẩu này được gửi Gemini dịch và ra `C ch.`.
  - Bản dịch rác đó **được lưu vào bộ nhớ** (`SubtitleMemory` / bộ nhớ chung).
  - Từ đó cứ nghe `ち` là lấy lại `C ch.` từ bộ nhớ (10:02:08, 10:06:21), **kể cả khi đã bật Tăng cường**.
  - `HallucinationFilter` hiện **không có quy tắc nào** về mẩu quá ngắn.
- **Mong muốn 2, chọn độ nhạy tự động:** founder muốn Subio tự chọn độ nhạy theo cảnh (người nói nhỏ, 2–3 người) thay vì chỉnh tay trong Nâng cao. **Nhưng vẫn giữ chỉnh tay** để dùng khi Tự động không ổn.

## Việc cần làm

### 1. Chặn phụ đề rác từ mẩu quá ngắn

- Sau khi nhận ra chữ, mẩu chỉ gồm **1 chữ kana/kanji vô nghĩa** (bỏ dấu câu; ví dụ `ち`, `そ`, `い`, `で`, `し`) thì **không dịch, không hiện, không lưu**.
- **Giữ** các tiếng đáp có nghĩa. Làm danh sách trắng nhỏ, ví dụ: `はい`, `うん`, `ええ`, `え？`, `あ`, `ああ`, `ね`, `何`. Tương tự cho tiếng Trung và tiếng Hàn nếu có.
- **Không lưu vào bộ nhớ** (riêng từng video và bộ nhớ chung) bản dịch rác:
  - bản dịch không có nghĩa tiếng Việt;
  - bản dịch quá ngắn so với câu gốc khi câu gốc dài;
  - bản dịch có dạng chữ cái lẻ như `C ch.`.
- **Dọn bộ nhớ đã có:**
  - xóa các dòng có bản dịch rác kiểu `C ch.` khi nạp bộ nhớ, hoặc bỏ qua chúng khi tra;
  - **không xóa** file bộ nhớ của founder.
- Thêm test cho các trường hợp trên.

### 2. Mức "Tự động" trong ô Độ nhạy nghe (VAD)

- Thêm lựa chọn **"Tự động (theo cảnh)"**.
  - Khi bật Tăng cường lời thoại: ô Độ nhạy **mở lại**, mặc định chọn **Tự động**.
  - **4 mức chỉnh tay cũ giữ nguyên** để founder chọn khi cần.
- Cách hoạt động của Tự động:
  - Bộ tăng lời của Việc 19 vẫn làm việc trước, như bây giờ.
  - **Chỉ hạ ngưỡng khi đủ cả 2 điều kiện:** tiếng **sau khi đã tăng** vẫn còn quá nhỏ, và nền **không có nhạc** (dùng sẵn ước lượng mức nền và độ lệch hai bên stereo của Việc 19).
  - Mức hạ **thấp nhất 0,15**, không bao giờ xuống 0,10.
  - Có nhạc hoặc cảnh to: giữ 0,25 / 0,175.
  - Hạ và trả ngưỡng từ từ, có độ trễ, để không nhảy qua lại liên tục.
- Ghi vào nhật ký `[vad-cau-hinh]` / `[vad-tu-dong]` mỗi lần ngưỡng đổi, kèm lý do.

### 3. Nhỏ: tick Tăng cường có tác dụng ngay

Founder phải bấm Dừng rồi Bắt đầu thì Tăng cường mới có tác dụng. Nếu làm được an toàn: đổi công tắc thì tự khởi động lại phần nghe. Không làm được thì hiện dòng nhắc "Bấm Dừng rồi Bắt đầu để áp dụng".

## Nghiệm thu (đo bằng `dialogbench`, so với PR #13 hiện tại)

- Clip **chỉ nhạc** và **im lặng**: **phụ đề ma = 0** ở cả chế độ Tự động.
- 5 loại clip khó: số câu bắt được **không giảm**; CER không xấu hơn.
- Thêm clip có mẩu ngắn `ち` / `そ` lẫn trong lời: **không còn phụ đề rác**.
- Tắt Tăng cường: Subio chạy **giống hệt** bản hiện tại.
- Build + toàn bộ test xanh.
- Build bản chạy thử mới ở `C:\Users\cuong\Desktop\Subio-viec19b-<ngày>\`, **không ghi đè** bản Việc 19.

## Báo cáo

Ghi `bao-cao/YYYY-MM-DD-viec-19b.md` trên cùng nhánh, gồm:
- bảng đo trước / sau;
- tách rõ **đã chạy thử thật** và **chưa kiểm**;
- số credit đã dùng.
