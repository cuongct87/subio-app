# Viec 12: chuan bi do bo dich tren may (chi nghien cuu, khong vao app).
# Tao moi truong Python rieng, tai model tu Hugging Face (cong khai, mien phi), chuyen sang CTranslate2 int8.
# Model nam o %LOCALAPPDATA%\Subio\models\dich-thu (KHONG dua len Git).
# Chay: powershell -NoProfile -ExecutionPolicy Bypass -File tools\dich-tren-may\chuan-bi.ps1 [log]
param([string]$Log = "$env:TEMP\kiro\chuan-bi12.log")
$ErrorActionPreference = 'Continue'
# 04B: log phai la duong dan tuyet doi — truyen duong dan tuong doi/drive-relative gay loi ADS.
if (-not [IO.Path]::IsPathRooted($Log)) { $Log = Join-Path $env:TEMP $Log }
$root = "$env:LOCALAPPDATA\Subio"
$venv = "$root\venv-dich"
$models = "$root\models\dich-thu"
New-Item -ItemType Directory -Force $models | Out-Null
function L($s) { Add-Content -Encoding utf8 $Log ((Get-Date -Format 'HH:mm:ss') + ' ' + $s) }
Set-Content -Encoding utf8 $Log ''

if (-not (Test-Path "$venv\Scripts\python.exe")) { & py -3.13 -m venv $venv; L 'tao venv' }
$py = "$venv\Scripts\python.exe"
& $py -m pip install -q --upgrade pip 2>&1 | Select-Object -Last 2 | ForEach-Object { L "pip: $_" }
& $py -m pip install -q torch --index-url https://download.pytorch.org/whl/cpu 2>&1 | Select-Object -Last 3 | ForEach-Object { L "pip torch: $_" }
& $py -m pip install -q ctranslate2 sentencepiece transformers psutil sacremoses protobuf 2>&1 | Select-Object -Last 3 | ForEach-Object { L "pip: $_" }
L ('ctranslate2 ' + (& $py -c "import ctranslate2; print(ctranslate2.__version__)" 2>&1))
L ('transformers ' + (& $py -c "import transformers; print(transformers.__version__)" 2>&1))

$conv = "$venv\Scripts\ct2-transformers-converter.exe"
$list = [ordered]@{
  'opus-mt-en-vi' = 'Helsinki-NLP/opus-mt-en-vi'
  'opus-mt-ja-vi' = 'Helsinki-NLP/opus-mt-ja-vi'
  'opus-mt-zh-vi' = 'Helsinki-NLP/opus-mt-zh-vi'
  'opus-mt-ko-en' = 'Helsinki-NLP/opus-mt-ko-en'
  'opus-mt-ja-en' = 'Helsinki-NLP/opus-mt-ja-en'
  'opus-mt-zh-en' = 'Helsinki-NLP/opus-mt-zh-en'
  'm2m100-418m'   = 'facebook/m2m100_418M'
  'qwen3-0.6b'    = 'Qwen/Qwen3-0.6B'
  # 04B: NLLB-200 distilled 600M — CC-BY-NC 4.0: founder cho phép model phi thương mại cho dùng cá nhân
  # (ghi công Meta + tuân ShareAlike/Attribution; KHÔNG đưa vào bản thương mại).
  'nllb-200-600m' = 'facebook/nllb-200-distilled-600M'
}
foreach ($name in $list.Keys) {
  $dst = "$models\$name"
  if (Test-Path "$dst\model.bin") { L "co san $name"; continue }
  $t = Get-Date
  $extra = @()
  if ($name -like 'opus-mt-*') { $extra = @('--copy_files', 'source.spm', 'target.spm') }
  if ($name -eq 'm2m100-418m') { $extra = @('--copy_files', 'sentencepiece.bpe.model') }
  if ($name -eq 'nllb-200-600m') { $extra = @('--copy_files', 'sentencepiece.bpe.model', 'special_tokens_map.json') }
  if ($name -like 'qwen*') { $extra = @('--copy_files', 'tokenizer.json', 'tokenizer_config.json', 'vocab.json', 'merges.txt') }
  $r = & $conv --model $list[$name] --output_dir $dst --quantization int8 --force @extra 2>&1
  $ok = Test-Path "$dst\model.bin"
  L ("{0}: {1} sau {2:N0} s {3}" -f $name, ($(if ($ok) { 'OK' } else { 'LOI' })), ((Get-Date) - $t).TotalSeconds, ($(if ($ok) { '' } else { ($r | Select-Object -Last 3) -join ' / ' })))
}
L 'XONG-CHUAN-BI'
