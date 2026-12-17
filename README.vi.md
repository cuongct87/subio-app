# Subio

**[English](README.md)** · Sản phẩm của **C87 Studio** · Công khai mã nguồn, **miễn phí cho mục đích không kinh doanh** ([giấy phép](LICENSE))

> **Giấy phép:** mã Subio theo **PolyForm Noncommercial 1.0.0**: ai cũng được tải, dùng, sửa, chia sẻ, nhưng **không được đem bán** hay dùng trong sản phẩm, dịch vụ kinh doanh. Đây là giấy phép *công khai mã* (source-available), không phải "mã nguồn mở" chuẩn OSI.
> **Dùng để kinh doanh:** liên hệ C87 Studio để xin bản quyền riêng. Liên hệ: _C87 Studio sẽ bổ sung_.
> **Tên và logo "Subio"** thuộc C87 Studio; bản sửa phát hành riêng phải đổi tên. Thư viện và model bên thứ ba giữ giấy phép của họ: xem [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Muốn góp sửa: [CONTRIBUTING.md](CONTRIBUTING.md).

App Windows bắt tiếng từ bất kỳ app nào (trình duyệt, VLC, Zoom/Teams/Meet…) và hiện phụ đề, dịch theo thời gian thực. Tên trên cửa hàng dự kiến: **"Subio – Vietsub & dịch trực tiếp"**. Sản phẩm của C87 Studio.

| Đọc gì | Ở đâu |
| --- | --- |
| Luật cho AI | `AGENTS.md` |
| Việc đang giao | `giao-viec/` |
| Báo cáo / phản hồi | `bao-cao/`, `phan-hoi/` |
| Giấy phép | `LICENSE`, `THIRD-PARTY-NOTICES.md`, `giay-phep/` |

Trạng thái: **Mốc 3** (đang làm trên nhánh `poc/moc-3`): nghe bằng SenseVoice / Whisper trên máy, dịch sang tiếng Việt bằng Gemini (khóa của người dùng).

**Nhận dạng giọng nói: SenseVoice-Small – Alibaba FunAudioLLM (FunASR Model License 1.1)**


---

## App làm được gì

1. Liệt kê các app đang có âm thanh (tên + biểu tượng). Bạn chọn 1 app.
2. Bắt tiếng **chỉ của app đó** (tiếng app khác không lọt vào).
3. Lọc bỏ đoạn im lặng (Silero VAD), đưa từng câu nói vào Whisper chạy ngay trên máy (không gọi mạng, không tốn tiền).
4. Hiện phụ đề tiếng gốc trong một cửa sổ trong suốt, luôn nằm trên cùng, chuột bấm xuyên qua được.
5. Ghi log độ trễ (mili giây) và số trung bình.

Thêm từ Mốc 2 (theo số đo ở `bao-cao/2026-11-20-moc-2.md`):

6. **Chạy bằng card đồ họa** (Vulkan) nếu máy có; không có hoặc lỗi thì tự dùng CPU. Màn hình chính ghi rõ đang chạy bằng gì.
7. **Chữ hiện dần** (chỉ khi chạy card đồ họa): trong lúc người còn đang nói, cứ khoảng 1 giây phụ đề hiện **chữ tạm** (chữ nghiêng, màu nhạt); nói xong câu thì **chữ chính thức** (chữ trắng) thay vào.
8. **Câu dài không phải chờ:** mỗi đoạn tối đa 6 giây, cắt ở chỗ ngắt hơi nhỏ nhất. Video nói liền mạch (bài giảng) không còn chờ 15 giây mới có chữ.
9. **Chọn ngôn ngữ của video** (Tự nhận diện, Anh, Nhật, Hàn, Trung, Tây Ban Nha). Chọn sẵn thì ít lỗi hơn một chút và chạy nhanh hơn. App nhớ lựa chọn lần trước.
10. **Tiếng Trung: chọn Giản thể hoặc Phồn thể.** Không chọn thì Whisper hay trộn hai kiểu chữ trong cùng câu.
11. **Lọc chữ bịa:** bỏ các dòng Whisper tự thêm dù không ai nói, như "(字幕:…)", "字幕由…提供", "ご視聴ありがとうございました" (khi đoạn đó gần như không có tiếng), chuỗi lặp "んんんん".

Thêm từ Mốc 3:

12. **Tự chọn model nghe:** video tiếng Nhật, Trung, Anh, Hàn hoặc "Tự nhận diện" dùng **SenseVoice-Small** (chạy CPU, chính xác hơn Whisper base, xem `bao-cao/2026-11-20-chon-model.md`); tiếng khác dùng Whisper. Tiếng Trung phồn thể: SenseVoice ra chữ giản thể rồi đổi sang phồn thể kiểu Đài Loan bằng OpenCC (`s2twp`, ví dụ 软件 → 軟體). SenseVoice thiếu model hoặc lỗi thì tự chuyển sang Whisper. Chữ hiện dần bật cả trên CPU khi dùng SenseVoice.
13. **Dịch sang tiếng Việt** bằng Gemini với **khóa API của chính bạn**. Khóa được mã hóa bằng Windows (DPAPI), chỉ lưu trên máy, không ghi log. Mỗi câu gửi kèm 3 câu trước làm ngữ cảnh. Yêu cầu gửi với `store=false` để Google không lưu lại.
14. **Ô "Phụ đề hiện bằng"** ngay cạnh ô ngôn ngữ video: Tiếng Việt (mặc định) / Tiếng gốc / Song ngữ (gốc trên, Việt dưới). Đổi được ngay khi đang nghe bằng ô chọn, nút nhỏ trên thanh phụ đề, hoặc phím **`Ctrl + Alt + M`**. Chế độ Tiếng Việt khi bản dịch chưa về thì hiện tạm chữ gốc màu nhạt.
15. **Bấm Bắt đầu thì cửa sổ chính tự thu nhỏ**; nút **"Mở Subio"** trên thanh phụ đề mở lại.
16. **Ghi nhớ phụ đề theo video** (tên app + tiêu đề cửa sổ, ví dụ tab YouTube): lưu cả chữ gốc và bản dịch. Xem lại video đó, câu nào nghe ra giống câu đã lưu từ 90% trở lên (sau khi bỏ dấu câu, khoảng trắng) thì lấy bản dịch cũ, không gọi API. Nút **"Phụ đề đã lưu"** mở thư mục.
17. Màn hình **Giới thiệu** ghi nguồn các model và thư viện.

## Bản dùng thử (không cần cài .NET)

- Tải file `Subio-dungthu-<ngày>-<mã>.zip` ở mục **Releases** của repo (bản Pre-release `dungthu-<ngày>`), giải nén, làm theo `HUONG-DAN.txt` trong đó: chạy `vc_redist.x64.exe` một lần → bấm đúp `Subio\Subio.exe` → nếu Windows hiện "Windows đã bảo vệ máy tính" thì bấm **Thông tin thêm → Vẫn chạy**.
- Tự đóng gói lại: `powershell -NoProfile -ExecutionPolicy Bypass -File tools\dong-goi.ps1` (cần .NET 8 SDK và mạng để tải `vc_redist.x64.exe` từ Microsoft). Ra file zip trong `artifacts\` (không đưa vào Git). Gói không có model AI, khóa hay log.

## Cần có (khi tự build từ mã nguồn)

- **Windows 11** (hoặc Windows 10 bản 20348 trở lên). Bản Windows cũ hơn không bắt tiếng theo từng app được.
  Xem bản của máy: bấm `Win + R`, gõ `winver`, Enter.
- **.NET 8 SDK** (miễn phí của Microsoft). Kiểm tra: mở PowerShell, gõ `dotnet --version`, ra số bắt đầu bằng `8.` là được.
  Chưa có thì cài: `winget install Microsoft.DotNet.SDK.8`, rồi **đóng và mở lại** PowerShell.
- **Microsoft Visual C++ Redistributable x64, bản 14.40 trở lên** (miễn phí, của Microsoft). Bản cũ hơn (ví dụ 14.36) làm thư viện lọc im lặng không khởi động được.
  Cài hoặc nâng cấp: `winget install Microsoft.VCRedist.2015+.x64` (Windows sẽ hỏi quyền quản trị, bấm Yes).
  Kiểm tra: chạy `.\tools\Subio.Probe\bin\Release\net8.0-windows\Subio.Probe.exe ortcheck` sau khi build; dòng cuối phải là `Dung: khong nap onnxruntime cua System32.`
  Bản dùng thử (zip) đã kèm sẵn bộ cài `vc_redist.x64.exe` của Microsoft, vì máy người dùng phổ thông thường thiếu bản mới.
- Kết nối mạng **lần chạy đầu tiên** để tải model Whisper và Silero (khoảng 150 MB). Nghe ra chữ chạy trên máy, không cần mạng; **dịch** thì cần mạng.
- **Model SenseVoice** (khoảng 240 MB): app tự tải lần đầu từ GitHub Release công khai [`cuongct87/subio-models` – `sensevoice-small-int8-v1`](https://github.com/cuongct87/subio-models/releases/tag/sensevoice-small-int8-v1), có phần trăm tiến trình, kiểm SHA-256, đặt vào `%LOCALAPPDATA%\Subio\models\sensevoice-small`. Mất mạng / tải lỗi thì app dùng Whisper và báo rõ, lần Bắt đầu sau thử tải lại. Địa chỉ tải nằm ở một chỗ: `src/Subio.Core/Download/ModelSources.cs`.
  Muốn tải trước bằng tay (không cần đăng nhập GitHub): `powershell -NoProfile -ExecutionPolicy Bypass -File tools\tai-sensevoice.ps1`.
- **Khóa Gemini** (không bắt buộc, để dịch): bấm **Lấy khóa miễn phí** trong app (mở https://aistudio.google.com/apikey và hiện hướng dẫn 3 bước). Bản miễn phí giới hạn khoảng 15 lần gọi / phút (app tự gộp câu để không vượt), có lúc chậm, và Google được dùng dữ liệu gửi lên để cải tiến sản phẩm; bản trả phí thì không.

## Build và chạy (từng bước)

1. Mở thư mục `subio` trong File Explorer.
2. Bấm vào thanh địa chỉ, gõ `powershell`, Enter. Một cửa sổ PowerShell mở ra ngay tại thư mục này.
3. Gõ lệnh sau rồi Enter (chờ khoảng 1 phút):
   ```
   dotnet build -c Release
   ```
   Thấy dòng `Build succeeded` là xong.
4. Chạy app:
   ```
   .\src\Subio.App\bin\Release\net8.0-windows\Subio.exe
   ```
   (Hoặc mở thư mục `src\Subio.App\bin\Release\net8.0-windows` và nháy đúp `Subio.exe`.)

## Chế độ tự động (việc 11, mặc định bật)

- Mở Subio rồi mở video ở bất kỳ đâu (YouTube trên Chrome / Edge / Cốc Cốc / Firefox, VLC, Media Player…): app phát tiếng liên tục ≥ 2 giây thì Subio tự nghe, **phụ đề tự hiện khi nghe ra lời nói**. Nhạc, tiếng game, tiếng thông báo (Zalo, Windows) không hiện phụ đề, không dịch. Video tiếng Việt thì không gọi API dịch.
- Dừng video ~10 giây thì phụ đề ẩn, ~15 giây thì dừng nghe (giữ phụ đề đã lưu). Phát lại thì tự chạy tiếp. Bật video ở app khác thì tự theo; nhiều app cùng phát thì ưu tiên app ở phía trước. Đóng app thì dừng ngay.
- Phụ đề **bám theo cửa sổ video**: giữa, sát đáy bên trong cửa sổ, rộng ~80% cửa sổ, cỡ chữ theo chiều cao cửa sổ; toàn màn hình thì chữ to hơn; cửa sổ thu nhỏ thì ẩn. Hai màn hình: phụ đề nằm trên màn hình có video.
- **Xem YouTube: phụ đề lệch khung video?** Bấm `Ctrl + Alt + L`, kéo phụ đề vào khung video rồi bấm `Ctrl + Alt + L` lần nữa – Subio sẽ nhớ (vị trí tương đối theo cửa sổ, riêng cho từng app). Hoặc xem toàn màn hình (phím F) cho vừa nhất. Về vị trí cũ: Nâng cao → **Đặt lại vị trí phụ đề**.
- Đóng cửa sổ chính thì Subio thu xuống **khay hệ thống** (góc phải thanh taskbar); bấm chuột phải biểu tượng: Mở Subio / Tạm tắt tự động / Thoát. **`Ctrl + Alt + S`** bật / tắt nhanh chế độ tự động. **Mở cùng Windows**: ô trong Nâng cao, mặc định tắt (lần đầu mở app sẽ hỏi một câu).
- Muốn tự chọn app như cũ: bỏ ô **Tự động**, chọn app, bấm **Bắt đầu**. Bấm **Dừng** thì chế độ tự động không bắt lại app đó cho tới khi app đó im tiếng.
- **Kiểu chữ (việc 14):** mặc định chữ trắng trơn, nhỏ (75% cỡ cũ), **không khung** để thấy hoạt cảnh video; phụ đề nằm thấp, cách đáy cửa sổ video 3,5%. Chữ lẫn vào hình thì đổi trong Nâng cao: **Kiểu chữ** (Chữ trơn / Chữ viền đen / Nền mờ / Nền đen), **Màu** (Trắng / Vàng), **Cỡ chữ** (Nhỏ / Vừa / Lớn) – áp dụng ngay.
- **Xem lại video đã xem (việc 13):** Subio đi theo "kịch bản" đã lưu – vừa có chữ tạm đầu tiên của câu (khoảng 1 giây sau khi người bắt đầu nói) là hiện câu tiếng Việt đã lưu, không chờ chốt câu, không tốn lượt dịch. Tua / đoạn chưa xem thì tự dò lại vị trí. Ô **"Xem lại: hiện đúng lúc nói"** trong Nâng cao (mặc định bật).

## Dùng app

1. Mở video có tiếng nói (ví dụ YouTube trên Chrome, hoặc phim trong VLC) và cho chạy.
2. Trong Subio, chọn **Ngôn ngữ của video** (không chắc thì để "Tự nhận diện"). Nếu chọn Tiếng Trung, chọn thêm **Kiểu chữ**: Giản thể (Trung Quốc đại lục) hoặc Phồn thể (Đài Loan, Hồng Kông).
3. Chọn **Phụ đề hiện bằng**: Tiếng Việt, Tiếng gốc hoặc Song ngữ.
4. Muốn dịch: dán **Khóa Gemini** vào ô, bấm **Lưu** (chỉ cần làm một lần). App tự kiểm tra ngay: thấy **"Khóa dùng được ✓"** là xong; khóa sai thì app báo rõ và không lưu. Chưa có khóa: bấm **Lấy khóa miễn phí**. Không có khóa thì phụ đề hiện tiếng gốc (ô kiểu phụ đề tự để "Tiếng gốc").
   App tự chọn model Gemini còn dùng được và tự đổi khi gặp lỗi; muốn chọn cố định thì mở mục **Nâng cao** (cũng có nút Xóa khóa và Mở thư mục log).
   Khi bản dịch về chậm nhiều lần, thanh phụ đề hiện một dòng nhắc nhỏ (tối đa 3 phút một lần).
   **Hỏi đáp:** khóa miễn phí được khoảng 500 lần gọi / ngày cho mỗi model; hết lượt thì app báo "Hết lượt miễn phí hôm nay" và tự thử model khác. Model đã hết lượt chỉ được thử lại khi **mở lại app** (kể cả khi bạn vừa bật thanh toán cho khóa).
   **Hỏi đáp – khóa mua ở shop (ví dụ ShopAIKey):** dán thẳng khóa đã mua vào ô **Khóa Gemini** rồi bấm **Lưu**, không cần chọn gì. App tự nhận: luôn thử Google trước (khóa Google không bao giờ bị gửi tới shop), chỉ khóa có dạng của shop (`sk-…`) mới thử shop trước; nơi nào nhận khóa thì dùng nơi đó, và tự chọn model dịch shop có (flash-lite trước). Khóa lỗi (sai, hết tiền, hết lượt) thì app báo rõ là lỗi của khóa và hiện nút **"Mua khóa ở ShopAIKey"** (chỉ mở trang của shop; Subio không bán khóa, không nhận tiền, chưa có liên kết với shop nào). Mục **Nâng cao** cho xem khóa đang dùng là của ai và chọn tay ("Khóa của"); khóa Google và khóa shop lưu riêng, đổi qua lại không phải dán lại. Lưu ý: khi dùng khóa shop, chữ phụ đề đi qua máy chủ của shop trước khi tới Google.
   (Danh sách nơi bán và shop được gợi ý nằm ở một chỗ: `src/Subio.Core/Translation/KeyProviders.cs`.)
5. Bấm **Làm mới danh sách**. Chọn app (ví dụ "Google Chrome" hoặc "VLC media player").
6. Bấm **Bắt đầu**. Lần đầu app tải model, thanh trạng thái hiện phần trăm. Cửa sổ chính tự thu nhỏ; dòng **Model nghe** cho biết đang dùng SenseVoice hay Whisper.
7. Phụ đề hiện ở cuối màn hình. Chữ nghiêng màu nhạt là chữ tạm (có thể còn đổi) hoặc chữ gốc đang chờ bản dịch; chữ trắng là chữ chính thức.
   Đổi kiểu phụ đề: nút **"Phụ đề: …"** trên thanh phụ đề hoặc **`Ctrl + Alt + M`**. Muốn đổi ngôn ngữ video thì bấm **Mở Subio**, **Dừng**, chọn lại, rồi **Bắt đầu**.
8. **Đổi vị trí phụ đề:** bấm **`Ctrl + Alt + L`** để mở khóa (viền vàng hiện ra), kéo phụ đề tới chỗ muốn đặt, rồi bấm **`Ctrl + Alt + L`** lần nữa để khóa lại (chuột lại bấm xuyên qua được).
9. Bấm **Dừng** khi xong. Độ trễ trung bình, trễ thêm của bước dịch và tiền ước tính hiện ngay trong cửa sổ.

## Log và model nằm ở đâu

- Log độ trễ: `%LOCALAPPDATA%\Subio\logs\latency-<ngày-giờ>.log` (nút **Mở thư mục log** trong mục Nâng cao).
  Mỗi dòng: giờ, độ trễ (ms), thời gian Whisper chạy (ms), độ dài đoạn tiếng (ms), ngôn ngữ, chữ. Dòng cuối `# TỔNG KẾT` có độ trễ trung bình.
  Độ trễ tính **từ lúc Subio chốt xong một đoạn tiếng** (sau khoảng 0,5 giây im lặng) **tới lúc chữ chính thức hiện trên phụ đề**. Chữ tạm không ghi vào log.
  Từ Mốc 3 có thêm dòng `dich`: giờ, trễ thêm của bước dịch (ms), thời gian gọi API (ms), model (hoặc `bo-nho` nếu lấy từ bộ nhớ), token vào/ra, tiền ước tính, bản dịch.
- Lựa chọn ngôn ngữ / kiểu chữ / kiểu phụ đề / model dịch: `%LOCALAPPDATA%\Subio\settings.json` (không chứa khóa).
- Khóa Gemini (đã mã hóa): `%LOCALAPPDATA%\Subio\gemini-key.bin`. Nút **Xóa khóa** xóa file này.
- Phụ đề đã lưu: `%LOCALAPPDATA%\Subio\memory\<tên video>-<mã>.jsonl` (mỗi dòng một câu: giờ, ngôn ngữ, model nghe, chữ gốc, bản dịch, model dịch).
- Model: `%LOCALAPPDATA%\Subio\models`. App tự tải lần đầu, kiểm tra kích thước và mã SHA-256; file sai thì xóa và tải lại. Model **không** nằm trong Git.

## Cấu trúc mã

| Thư mục | Nội dung |
| --- | --- |
| `src/Subio.Core` | Phần lõi, không phụ thuộc Windows (dùng lại cho Android sau này): đổi tần số, Silero VAD, cắt đoạn, Whisper, tải model, log độ trễ. |
| `src/Subio.Windows` | Tầng Windows: bắt tiếng WASAPI Process Loopback, liệt kê phiên âm thanh (tự viết lớp gọi COM). |
| `src/Subio.App` | Giao diện WPF: màn hình chọn app, cửa sổ phụ đề. |
| `tests/Subio.Tests` | Kiểm thử tự động: chạy `dotnet test`. |
| `tools/Subio.Probe` | Công cụ dòng lệnh để kiểm thử từng bước (không phát hành cho người dùng): `list`, `capture <pid> <giây> <file.wav>`, `transcribe <file.wav>`, `ortcheck`, `testset`, `reference`, `bench`, `cer`, `live <pid|tên app> <giây> [ngôn ngữ] [simplified|traditional]` (chạy luồng của app không cần giao diện). |
| `tools/Subio.ProbeSense` | Như Subio.Probe, thêm SenseVoice bản sherpa-onnx tải sẵn **chỉ để đo** ở Mốc 2. Không đi kèm app. |
| `tools/Subio.Probe` (Mốc 3) | Thêm `bench … sense-app …` (đo đúng mã SenseVoice của app), `gemini-text <model> [ngôn ngữ]`, `gemini-audio <model> [ja,ko]` (dùng khóa đã lưu trong app). |

## Thư viện và giấy phép

Mọi thứ đi kèm app đều dùng giấy phép dễ dãi (MIT, Apache 2.0) hoặc giấy phép model cho phép dùng kèm; bản tiếng Anh ở `THIRD-PARTY-NOTICES.md`.

| Thành phần | Phiên bản | Giấy phép | Đi kèm app? |
| --- | --- | --- | --- |
| .NET 8 (runtime, WPF) | 8.0 | MIT | Có |
| [Whisper.net](https://github.com/sandrohanea/whisper.net) | 1.9.1 | MIT | Có |
| Whisper.net.Runtime (gồm [whisper.cpp](https://github.com/ggml-org/whisper.cpp)) | 1.9.1 | MIT | Có |
| Whisper.net.Runtime.Vulkan (chạy bằng card đồ họa) | 1.9.1 | MIT | Có |
| [Microsoft.ML.OnnxRuntime.Managed](https://github.com/microsoft/onnxruntime) (phần .NET) | 1.28.0 | MIT | Có |
| onnxruntime.dll (đi kèm gói sherpa-onnx, dùng chung cho Silero VAD và SenseVoice) | 1.28.2 | MIT | Có |
| [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (`org.k2fsa.sherpa.onnx`) | 2.0.2 | Apache 2.0 | Có |
| System.Security.Cryptography.ProtectedData (mã hóa khóa bằng DPAPI) | 8.0.0 | MIT | Có |
| Model [Silero VAD](https://github.com/snakers4/silero-vad) | v5.1.2 | MIT | Tải lần đầu |
| Model Whisper base (OpenAI, bản ggml) | ggml-base | MIT | Tải lần đầu |
| Model SenseVoice-Small (Alibaba FunAudioLLM), int8, tự chuyển từ trọng số chính thức | run 44729161849 (main) | FunASR Model License 1.1 (founder đã hỏi luật sư, được dùng thương mại; bản giấy phép ở `giay-phep/`) | Tải lần đầu (GitHub Release `cuongct87/subio-models`) |
| [OpenccNetLib](https://github.com/laisuk/OpenccNet) (đổi chữ Trung giản → phồn, kiểu Đài Loan `s2twp`) | 1.7.1 | MIT; từ điển của [OpenCC](https://github.com/BYVoid/OpenCC) Apache 2.0; kéo theo System.Formats.Cbor, System.Memory, System.Text.Json, ZstdSharp.Port (đều MIT) | Có |
| Google Gemini API | – | Điều khoản Google; khóa của người dùng | Không (dịch vụ ngoài) |
| xunit, xunit.runner.visualstudio | 2.5.3 | Apache 2.0 | Không (chỉ để test) |
| Microsoft.NET.Test.Sdk, coverlet.collector | 17.8 / 6.0 | MIT | Không (chỉ để test) |
| System.Diagnostics.PerformanceCounter | 8.0.1 | MIT | Không (chỉ công cụ đo) |
| Model SenseVoice-Small bản sherpa-onnx tải sẵn (bên thứ ba) | int8, 2024-07-17 | FunASR Model License 1.1 | Không (chỉ công cụ đo Mốc 2) |

Microsoft Visual C++ Redistributable x64 (bộ cài `vc_redist.x64.exe`, tải nguyên bản từ https://aka.ms/vs/17/release/vc_redist.x64.exe, có chữ ký số của Microsoft) do Microsoft cấp phép và cho phép phân phối kèm phần mềm. Bản dùng thử (zip) **kèm nguyên bộ cài này** (không tách DLL ra), người dùng tự bấm cài một lần. Các DLL `*_cor3.dll` trong thư mục app (ví dụ `vcruntime140_cor3.dll`, `D3DCompiler_47_cor3.dll`) là một phần của .NET 8 / WPF (MIT), không phải bộ VC++ ở trên.
