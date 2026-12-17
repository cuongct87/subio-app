# Subio – live subtitles & translation for any Windows app

**[Tiếng Việt](README.vi.md)** · Made by **C87 Studio** · Source-available, **free for noncommercial use** ([license](LICENSE))

Subio listens to **one app at a time** on your Windows PC (a browser tab, VLC, Zoom, Teams, Meet…), turns speech into text **on your own computer**, and shows translated subtitles in a floating window on top of everything. It was built for Vietnamese viewers first, so the default subtitle language is Vietnamese.

> Demo GIF: coming soon.

## What it does

- **Captures audio from a single app** (Windows per-process loopback) – other apps' sound does not leak in.
- **Speech-to-text on your PC:** SenseVoice-Small for Japanese, Chinese, English and Korean; Whisper for other languages. Runs on the GPU (Vulkan) when available, otherwise on the CPU. No cloud, no cost.
- **Translation with your own free Gemini key** (optional). The key is encrypted with Windows DPAPI and stays on your PC.
- **Easy-to-read subtitles:** yellow text with a black outline, always on top, click-through. Show translation, original, or both (`Ctrl + Alt + M`).
- **Remembers subtitles per video:** rewatch a video and saved translations are reused without calling the API.
- Silence filtering (Silero VAD), partial text while someone is still speaking, filtering of words Whisper invents.

Right now subtitles are translated **into Vietnamese only**; choosing other target languages and an English interface are planned.

## Requirements

- **Windows 11**, or Windows 10 build **20348** or later (older builds cannot capture a single app). Check with `Win + R` → `winver`.
- Internet on the **first run** to download the speech models (Silero + Whisper ≈ 150 MB, SenseVoice ≈ 240 MB). Speech-to-text then works offline; translation needs internet.
- A **Gemini API key** if you want translation – free from Google AI Studio (see below).

## Download and run

1. Open **[Releases](../../releases)** and download the latest `Subio-…zip`.
2. Unzip it. Run `vc_redist.x64.exe` once (Microsoft's free Visual C++ runtime, included in the zip).
3. Double-click `Subio\Subio.exe`.
4. Windows may show a blue screen **"Windows protected your PC"** because Subio is not code-signed yet. Click **More info → Run anyway**.

## Get a free Gemini key

1. In Subio, click **Lấy khóa miễn phí** ("Get a free key"; the interface is in Vietnamese for now). It opens https://aistudio.google.com/apikey.
2. Sign in with a Google account and click **Create API key**.
3. Paste the key into Subio. The free tier allows about 15 requests per minute (Subio batches sentences to stay under it). On the free tier Google may use the text you send to improve its products.

## Build from source

You need the **.NET 8 SDK** (`winget install Microsoft.DotNet.SDK.8`) and Visual C++ Redistributable x64 14.40 or newer (`winget install Microsoft.VCRedist.2015+.x64`).

```
dotnet build -c Release
.\src\Subio.App\bin\Release\net8.0-windows\Subio.exe
```

Make the portable zip yourself: `powershell -NoProfile -ExecutionPolicy Bypass -File tools\dong-goi.ps1` (output in `artifacts\`, never committed). The zip contains no AI models, keys or logs.

Detailed build notes, troubleshooting and the project history are in Vietnamese in [README.vi.md](README.vi.md).

## License

- **Code:** [PolyForm Noncommercial 1.0.0](LICENSE). You may use, change and share Subio **for any noncommercial purpose**. Selling it, or using it in a commercial product or service, is **not** allowed under this license. This is a *source-available* license, not an OSI "open source" license.
- **Commercial use:** contact C87 Studio for a separate license. Contact: _to be added by C87 Studio_.
- **Name and logo:** "Subio" and its logo belong to C87 Studio. If you publish a modified version, give it a different name.
- **Third-party components and models** keep their own licenses: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Speech recognition: SenseVoice-Small – Alibaba FunAudioLLM (FunASR Model License 1.1).

## Contributing

Bug reports and fixes are welcome – see [CONTRIBUTING.md](CONTRIBUTING.md). This project is built by a non-programmer founder working with AI assistants; the `giao-viec/`, `bao-cao/` and `phan-hoi/` folders (in Vietnamese) are the real task, report and review notes from that process.
