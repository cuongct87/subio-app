# Việc 09 – Bản dùng thử Subio (zip) – báo cáo

Nhánh: `poc/khoa-shop`. Không gộp vào main.

## Kết quả

- **Release (Pre-release):** https://github.com/cuongct87/subio/releases/tag/dungthu-20261121 (tag `dungthu-20261121` trỏ commit `4bc1b45` trên `poc/khoa-shop`).
- **File:** `Subio-dungthu-20261121-4bc1b45.zip` – **113,0 MB** (118 448 489 byte), giải nén ra 253 MB, 500 file. Zip không nằm trong Git (`artifacts/` đã thêm vào `.gitignore`).
- Trên máy Kiro: `C:\Users\cuong\Desktop\subio\artifacts\Subio-dungthu-20261121-4bc1b45.zip`.

## Đã làm

1. `tools/dong-goi.ps1` (chạy lại được nhiều lần): `dotnet publish` Release, `win-x64`, **tự chứa .NET 8** (không cần cài .NET), không dùng single-file (để thư viện native nạp bình thường). Bỏ file `.pdb` và thư mục ngôn ngữ phụ của .NET (cs, de, fr…).
   - Script tự kiểm tra có đủ: `Subio.exe`, `onnxruntime.dll` **1.28.2**, `sherpa-onnx-c-api.dll`, Whisper (`runtimes\win-x64\whisper.dll` và bản Vulkan), từ điển OpenCC `dicts\`.
   - Script dừng lại nếu thấy file `.onnx/.bin/.gguf/.log/.jsonl` hoặc tên có chữ `key` trong gói, nên model, khóa và log không lọt vào. Gói không lấy gì từ `%LOCALAPPDATA%\Subio`.
2. **VC++ Runtime:** kèm **nguyên bộ cài `vc_redist.x64.exe`** bản 14.44.35211 (tải từ https://aka.ms/vs/17/release/vc_redist.x64.exe, script kiểm chữ ký số Microsoft hợp lệ). Không tách DLL ra để chép cạnh app: máy Kiro không có thư mục redist của Visual Studio, còn chép DLL từ System32 thì không chắc đúng điều khoản. `HUONG-DAN.txt` bảo người dùng chạy bộ cài này một lần. README đã sửa dòng giấy phép.
3. `HUONG-DAN.txt` (tiếng Việt, UTF-8 có BOM để Notepad đọc đúng), nội dung lấy từ `tools/dong-goi/HUONG-DAN.txt`: giải nén → cài `vc_redist.x64.exe` → bấm đúp `Subio\Subio.exe` → "Windows đã bảo vệ máy tính" thì bấm **Thông tin thêm → Vẫn chạy** → lần đầu tải model (cần mạng) → dán khóa (Google hoặc mua ở shop) → Lưu → chọn app → Bắt đầu.
4. README: thêm mục "Bản dùng thử", sửa dòng VC++.

## Đã chạy thử thật – **chỉ thử trên máy Kiro**

Máy là Windows 11 Home nên không có Windows Sandbox. Không có máy sạch.
- Giải nén zip sang thư mục khác (`%TEMP%\kiro\sach`), chạy với PATH đã bỏ dotnet và không có `DOTNET_ROOT`.
- Tạm cất model của app sang chỗ khác để app phải tự tải.
- **Cửa sổ app mở sau khoảng 1,5 giây.** Ô ngôn ngữ, ô kiểu phụ đề và danh sách app đều hoạt động, danh sách liệt kê được app đang phát tiếng.
- App tự tải lại Silero VAD và SenseVoice (240 MB) từ Release `subio-models`, xong trong khoảng 10 giây.

## Chưa kiểm tra

- **Chưa chạy phụ đề tiếng gốc trên video bằng bản zip.** Script thử tự động chọn sai tiến trình phát tiếng nên chưa bấm được Bắt đầu. Đã dừng ở lần lỗi thứ hai theo luật. Đề nghị founder thử tay: giải nén, mở YouTube, bấm Bắt đầu.
- Chưa thử trên máy chưa từng cài VC++ (máy Kiro đã có bản 14.52).
- Chưa thử Whisper (card đồ họa / CPU) và phần dịch Gemini bằng bản zip.
- Chưa thử cảnh báo SmartScreen. File tải từ GitHub mới bị Windows đánh dấu, máy Kiro chạy file giải nén tại chỗ nên không hiện.

## Cảnh báo

- App chưa có chữ ký số, nên Windows SmartScreen sẽ hỏi (đã ghi cách bấm qua trong hướng dẫn). Một số phần mềm diệt virus có thể chặn.
- Repo `cuongct87/subio` để riêng tư, nên người thử cần được mời vào repo mới tải được file. Muốn gửi người ngoài thì phải tải zip về rồi gửi tay.
- Lần thử của Kiro đã tạm cất model của founder sang `%LOCALAPPDATA%\Subio\kiro-sao-luu-viec09` (xem lệnh trả về ở cuối báo cáo).

## Câu hỏi cho founder

- Giữ cách "kèm bộ cài vc_redist" hay muốn tìm cách chép DLL cạnh app (không phải bấm cài)?

## Trả model về như cũ (chạy trong PowerShell, đã tắt Subio)

```
$m="$env:LOCALAPPDATA\Subio\models"; $b="$env:LOCALAPPDATA\Subio\kiro-sao-luu-viec09"
'sensevoice-small','ggml-base.bin','silero_vad_v5.1.2.onnx' | % { if (Test-Path "$b\$_") { if (Test-Path "$m\$_") { Remove-Item "$m\$_" -Recurse -Force }; Move-Item "$b\$_" "$m\$_" } }
Remove-Item $b -ErrorAction SilentlyContinue
```

## Credit

Kiro không xem được số credit. Founder xem ở trang Usage của Kiro.
