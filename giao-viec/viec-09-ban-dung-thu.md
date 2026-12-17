# Giao việc cho Kiro – Subio: bản dùng thử để founder cài trên Windows (21/11/2026, founder duyệt 09:44)

Làm trên nhánh **`poc/khoa-shop`** (bản mới nhất, có việc 07 + 08). **Chưa gộp vào `main`.** Nếu cần sửa code / thêm script thì commit lên chính nhánh này.

## Mục tiêu
Founder (và máy Windows khác) tải **một file nén**, giải nén, bấm đúp `Subio.exe` là chạy. **Không cần cài .NET, không cần công cụ lập trình.**

## Làm
1. **Script đóng gói** `tools/dong-goi.ps1` (chạy lại được cho các bản sau):
   - `dotnet publish` `Subio.App` Release, `win-x64`, **self-contained** (có sẵn .NET 8). Tự chọn có gộp một file hay không, miễn chạy ổn (thư viện native OnnxRuntime / Whisper / SenseVoice phải chạy được).
   - **Kèm phần Microsoft VC++ Runtime** cần cho thư viện native, theo cách Microsoft cho phép phân phối (ưu tiên đặt DLL cạnh app – "app-local" – để không phải cài; nếu không được thì kèm `vc_redist.x64.exe` và hướng dẫn). Cập nhật dòng giấy phép trong README.
   - **Không** đưa file model (Whisper, Silero, SenseVoice) vào gói: app tự tải lần đầu như hiện tại. **Không** có khóa, log, file `%LOCALAPPDATA%\Subio` của founder trong gói.
   - Kèm `HUONG-DAN.txt` ngắn (tiếng Việt): giải nén → bấm đúp `Subio.exe` → nếu Windows hiện "Windows đã bảo vệ máy tính" thì bấm **Thông tin thêm → Vẫn chạy** (chưa có chữ ký số) → lần đầu tải model (cần mạng) → dán khóa (Google hoặc mua ở shop) → Lưu → chọn app → Bắt đầu.
   - Nén thành `Subio-dungthu-<ngày>-<commit ngắn>.zip`. Ghi dung lượng.
2. **Kiểm tra gói trên máy "sạch"** nếu được: Windows Sandbox (nếu máy bật được) hoặc thư mục / tài khoản Windows khác, chưa có .NET SDK trong PATH. Mở app, tải model, chạy thử phụ đề gốc với một video. Nếu không làm được máy sạch thì ghi rõ "chỉ thử trên máy Kiro".
3. **Đưa lên GitHub Releases** của repo `cuongct87/subio` (riêng tư): bản phát hành **đánh dấu Pre-release**, tag `dungthu-<ngày>` trỏ tới commit trên `poc/khoa-shop`, đính kèm file zip. Ghi chú phát hành tiếng Việt ngắn (có gì mới, cách cài, còn chưa có gì). **Không** đưa zip vào Git.
4. Báo cáo `bao-cao/YYYY-MM-DD-ban-dung-thu.md`: link Release, dung lượng, đã thử ở đâu, cảnh báo nếu có, credit đã dùng. Push, **không gộp**, dừng.

## Không làm trong việc này
- Không làm bộ cài (Next → Finish), chữ ký số, tự cập nhật, đưa lên Microsoft Store.
- Không đổi tính năng.
