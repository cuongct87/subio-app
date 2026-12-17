# Giao việc cho Kiro – Subio: tăng tốc bản dịch tiếng Việt (chỉ ĐO, chưa đổi app)

- **Founder duyệt:** 20/11/2026. Nhánh `poc/dich-nhanh` từ `main`.
- **Vấn đề:** bản dịch Gemini về chậm (~4–6 s mỗi câu với 3.5-flash-lite, ~8,5 s khi thử trên Chrome) trong khi chữ gốc hiện sau ~1 s.
- **Mục tiêu:** bản dịch hiện **≤ 1,5 s** sau chữ gốc chính thức, chất lượng đủ dùng cho người học tiếng.

## Đo các hướng (trên cùng bộ câu B3 của Mốc 3: chữ gốc SenseVoice 4 tiếng)
1. **Gemini – giảm trễ:** tắt / để mức suy nghĩ thấp nhất, bỏ bớt câu ngữ cảnh (0 / 1 / 3 câu), dùng chế độ trả kết quả dạng luồng (streaming) nếu API có. Ghi trễ và chất lượng từng kiểu.
2. **Dịch vụ dịch chuyên dụng:** Google Cloud Translation và Microsoft (Azure) Translator.
   - **Chỉ tra trước, chưa đăng ký:** giá, gói miễn phí (bao nhiêu ký tự / tháng), có cần thẻ thanh toán không, có hỗ trợ Nhật / Hàn / Trung / Anh → Việt không, điều khoản dữ liệu. Ghi link trang chính thức.
   - Báo founder trước; **chỉ đo khi founder tự tạo khóa** và nhập vào app (BYOK, mã hóa DPAPI như Gemini).
3. **(Tham khảo, không đo)** Model dịch chạy trên máy: liệt kê 1–2 model có giấy phép cho thương mại (MIT / Apache 2.0) hỗ trợ Nhật/Hàn/Trung/Anh → Việt, ước tính dung lượng, tốc độ trên CPU. Bỏ qua model có giấy phép cấm thương mại (ví dụ NLLB của Meta là CC-BY-NC).

## Báo cáo
`bao-cao/YYYY-MM-DD-dich-nhanh.md`: bảng trễ / chất lượng (5 câu mẫu mỗi tiếng) / tiền mỗi giờ cho từng hướng, đề xuất. Trần chi phí như Mốc 3. Dừng chờ founder.
