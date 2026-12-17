# Luật cho mọi AI làm việc trong repo Subio

- Hồ sơ founder, luật chung và hồ sơ dự án nằm ở repo `cuongct87/ai-council` (`AGENTS.md`, `ho-so/HO-SO-CHUNG.md`, `ho-so/subio.md`). Đọc trước khi làm.
- Đặc tả gốc (chuẩn duy nhất về kiến trúc): https://claude.ai/artifact/1eie5xmkGrC9hmHeX73moE — **giữ nguyên kiến trúc và quyết định đã chốt**, muốn đổi phải hỏi founder.
- Kiến trúc đã chốt: C# .NET 8 + WPF; bắt tiếng WASAPI Process Loopback (theo từng app); lọc im lặng Silero VAD (OnnxRuntime); nghe ra chữ Whisper.net trên máy hoặc API; dịch qua API do người dùng tự nhập khóa (BYOK).
- Chỉ làm đúng việc trong `giao-viec/`. Mỗi việc một nhánh, mở Pull Request, **không tự gộp vào main**. Founder duyệt.
- Không thêm dịch vụ trả phí, không tạo khóa API, không đưa khóa / mật khẩu vào repo.
- Không đưa file model AI (Whisper, Silero) lên Git — app tự tải lần đầu.
- Viết báo cáo tiếng Việt dễ hiểu; tách rõ việc đã chạy thử thật và việc chưa kiểm tra; ghi số credit đã dùng.

## Trao đổi qua GitHub (để founder không phải sao chép qua lại)
- **Kiro:** xong mỗi bước thì commit + push lên nhánh đang làm, và ghi báo cáo ngắn vào `bao-cao/YYYY-MM-DD-<viec>.md` (đã làm, chưa làm, câu hỏi, credit đã dùng). Không dán báo cáo dài vào chat.
- **Claude:** đọc báo cáo trên GitHub, ghi nhận xét vào `phan-hoi/YYYY-MM-DD-<viec>.md` trên nhánh `main`.
- **Trước khi làm tiếp**, Kiro chạy `git pull origin main` và đọc file mới nhất trong `phan-hoi/`.
- Founder chỉ cần nói với Claude "Kiro xong", và nói với Kiro "Đọc phản hồi mới nhất rồi làm tiếp". Quyết định vẫn chỉ có hiệu lực khi founder duyệt.
