# Third-party notices

Subio's own code is under the [PolyForm Noncommercial License 1.0.0](LICENSE). The components below are **not** covered by that license; each keeps its own license and copyright notice. All of them are permissive (MIT, Apache-2.0) or a model license that allows this use.

Licenses checked on 17 December 2026 from each project's LICENSE file (and nuget.org for OpenccNetLib). Licenses can change: check the links before each release.

## Shipped with the app

| Component | Version | License | Source |
| --- | --- | --- | --- |
| .NET 8 runtime and WPF | 8.0 | MIT | https://github.com/dotnet/runtime, https://github.com/dotnet/wpf |
| Whisper.net, Whisper.net.Runtime, Whisper.net.Runtime.Vulkan | 1.9.1 | MIT – Copyright (c) 2024 sandrohanea | https://github.com/sandrohanea/whisper.net |
| whisper.cpp (inside Whisper.net.Runtime) | bundled | MIT – Copyright (c) The ggml authors | https://github.com/ggml-org/whisper.cpp |
| Microsoft.ML.OnnxRuntime.Managed, onnxruntime.dll | 1.28 | MIT – Copyright (c) Microsoft Corporation | https://github.com/microsoft/onnxruntime |
| sherpa-onnx (`org.k2fsa.sherpa.onnx`) | 2.0.2 | Apache-2.0 | https://github.com/k2-fsa/sherpa-onnx |
| OpenccNetLib | 1.7.1 | MIT; bundled OpenCC dictionaries Apache-2.0 | https://github.com/laisuk/OpenccNet, https://github.com/BYVoid/OpenCC |
| System.Formats.Cbor, System.Memory, System.Text.Json, ZstdSharp.Port (via OpenccNetLib) | – | MIT | NuGet |
| System.Security.Cryptography.ProtectedData | 8.0.0 | MIT | https://github.com/dotnet/runtime |
| Microsoft Visual C++ Redistributable x64 (`vc_redist.x64.exe`, unmodified Microsoft installer in the zip) | 14.x | Microsoft redistributable license | https://aka.ms/vs/17/release/vc_redist.x64.exe |

## Models downloaded on first run (not in Git, not in the zip)

| Model | License | Source |
| --- | --- | --- |
| Silero VAD v5.1.2 | MIT – Copyright (c) 2020-present Silero Team | https://github.com/snakers4/silero-vad |
| Whisper (OpenAI), ggml conversions: base, small, large-v3-turbo | MIT – Copyright (c) 2022 OpenAI | https://github.com/openai/whisper, https://huggingface.co/ggerganov/whisper.cpp |
| SenseVoice-Small (Alibaba FunAudioLLM), int8 ONNX converted from the official weights | FunASR Model Open Source License 1.1 – attribution required: **"Speech recognition: SenseVoice-Small – Alibaba FunAudioLLM (FunASR Model License 1.1)"** | https://github.com/FunAudioLLM/SenseVoice, https://github.com/modelscope/FunASR/blob/main/MODEL_LICENSE, copy in [`giay-phep/`](giay-phep/), file hosted at https://github.com/cuongct87/subio-models |

## Online service (not shipped)

| Service | Terms |
| --- | --- |
| Google Gemini API, used with the user's own key | Google's terms of service for the Gemini API |

## Used only for tests and measuring tools (not shipped)

xunit and xunit.runner.visualstudio (Apache-2.0), Microsoft.NET.Test.Sdk and coverlet.collector (MIT), System.Diagnostics.PerformanceCounter (MIT), the third-party sherpa-onnx SenseVoice conversion used by `tools/Subio.ProbeSense` (FunASR Model License 1.1).
