# Contributing to Subio · Góp sửa cho Subio

**English below · Tiếng Việt ở dưới.**

## English

Thank you for helping! Subio is made by C87 Studio, a small team whose founder does not write code and works with AI assistants. Simple, clear reports help the most.

### Report a bug

1. Open **Issues → New issue → Bug report**.
2. Tell us: your Windows version (`Win + R` → `winver`), the Subio version (zip name), which app you captured (YouTube in Chrome, VLC…), the video language, and what you saw.
3. Attach the log if you can: `%LOCALAPPDATA%\Subio\logs`. **Remove your Gemini key or anything private first.** Subio never writes the key to logs, but check anyway.

### Send a fix

1. Fork the repo and create a branch from `main`.
2. Build and run the tests: `dotnet build -c Release` and `dotnet test`.
3. Keep the architecture: C# .NET 8 + WPF, WASAPI per-process loopback, Silero VAD, Whisper.net / SenseVoice on the PC, translation with the user's own key.
4. Do not add paid services, API keys, passwords or AI model files to the repo. Do not add GPL, AGPL or LGPL libraries.
5. Open a Pull Request to `main` and fill in the template. A person at C87 Studio reviews every PR; nothing is merged automatically.

### License of your contribution

Subio is under the [PolyForm Noncommercial License 1.0.0](LICENSE). By sending a contribution (code, text, images or anything else) you agree that:

- you have the right to send it, and
- **C87 Studio may use, change and license your contribution under any license, including granting commercial licenses for Subio.**

Without this, C87 Studio could not offer commercial licenses for the whole app. If you do not agree, please do not send a contribution.

## Tiếng Việt

Cảm ơn bạn đã giúp! Subio do C87 Studio làm; người sáng lập không viết code mà làm cùng các trợ lý AI. Báo lỗi càng rõ càng dễ sửa.

### Báo lỗi

1. Vào **Issues → New issue → Báo lỗi / Bug report**.
2. Ghi: bản Windows (`Win + R` → `winver`), bản Subio (tên file zip), app đang bắt tiếng (YouTube trên Chrome, VLC…), ngôn ngữ video và bạn thấy gì.
3. Gửi kèm log nếu được: `%LOCALAPPDATA%\Subio\logs`. **Xóa khóa Gemini và thông tin riêng trước khi gửi.** Subio không ghi khóa vào log, nhưng bạn vẫn nên xem lại.

### Gửi bản sửa

1. Fork repo, tạo nhánh mới từ `main`.
2. Build và chạy test: `dotnet build -c Release` và `dotnet test`.
3. Giữ kiến trúc: C# .NET 8 + WPF, bắt tiếng WASAPI theo từng app, Silero VAD, Whisper.net / SenseVoice chạy trên máy, dịch bằng khóa của chính người dùng.
4. Không thêm dịch vụ trả phí, khóa API, mật khẩu hay file model AI vào repo. Không thêm thư viện GPL, AGPL, LGPL.
5. Mở Pull Request vào `main`, điền đủ mẫu. Người của C87 Studio duyệt từng PR; không có gì tự gộp.

### Giấy phép phần bạn góp

Subio theo giấy phép [PolyForm Noncommercial 1.0.0](LICENSE). Khi gửi phần góp (mã, chữ, hình hay bất cứ thứ gì), bạn đồng ý rằng:

- bạn có quyền gửi phần đó, và
- **C87 Studio được dùng, sửa và cấp phép phần bạn góp theo bất kỳ giấy phép nào, kể cả cấp bản quyền kinh doanh cho Subio.**

Không có điều này thì C87 Studio không cấp bản quyền kinh doanh cho cả app được. Nếu bạn không đồng ý, xin đừng gửi phần góp.
