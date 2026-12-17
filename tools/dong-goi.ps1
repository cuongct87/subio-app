# Dong goi ban dung thu Subio (viec 09).
# Chay lai duoc nhieu lan:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\dong-goi.ps1
# Ket qua: artifacts\Subio-dungthu-<yyyyMMdd>-<commit ngan>.zip (khong dua vao Git).
# Trong zip: thu muc Subio\ (Subio.exe + thu vien, tu chua .NET 8), vc_redist.x64.exe, HUONG-DAN.txt.
# Khong co model AI, khoa, log hay noi dung %LOCALAPPDATA%\Subio.
# File nay chi dung chu ASCII (PowerShell 5 doc .ps1 theo ANSI); chu tieng Viet nam o tools\dong-goi\*.txt (UTF-8).

param(
    [string]$Dotnet = 'C:\Program Files\dotnet\dotnet.exe',
    [switch]$SkipVcRedistDownload
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
Set-Location $repo

$sha = (git rev-parse --short=7 HEAD).Trim()
$date = Get-Date -Format 'yyyyMMdd'
$dirty = git status --porcelain --untracked-files=no
if ($dirty) { Write-Warning 'Co thay doi chua commit; zip se khong khop dung commit.' }

$art = Join-Path $repo 'artifacts'
$stage = Join-Path $art 'dungthu'
$appDir = Join-Path $stage 'Subio'
$zipName = "Subio-dungthu-$date-$sha.zip"
$zip = Join-Path $art $zipName

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $appDir | Out-Null

# 1) Publish: Release, win-x64, tu chua .NET (khong can cai .NET).
#    Khong dung single-file de cac thu vien native (onnxruntime, sherpa, whisper) nap binh thuong.
& $Dotnet publish 'src\Subio.App\Subio.App.csproj' -nologo -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -p:SatelliteResourceLanguages=en -o $appDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish loi ($LASTEXITCODE)" }

# 2) Bo file khong can: pdb, xml tai lieu, thu vien native cua he may khac win-x64.
Get-ChildItem $appDir -Recurse -Include *.pdb | Remove-Item -Force
$rt = Join-Path $appDir 'runtimes'
if (Test-Path $rt) {
    Get-ChildItem $rt -Directory | Where-Object { $_.Name -ne 'win-x64' -and $_.Name -notmatch '^(vulkan|cpu|noavx|cuda)$' } |
        Remove-Item -Recurse -Force
    foreach ($sub in Get-ChildItem $rt -Directory | Where-Object { $_.Name -match '^(vulkan|cpu|noavx|cuda)$' }) {
        Get-ChildItem $sub.FullName -Directory | Where-Object { $_.Name -ne 'win-x64' } | Remove-Item -Recurse -Force
    }
}

# 3) Kiem tra file bat buoc.
$must = @('Subio.exe', 'Subio.dll', 'onnxruntime.dll', 'sherpa-onnx-c-api.dll', 'Whisper.net.dll', 'dicts')
foreach ($m in $must) {
    $hit = Get-ChildItem $appDir -Recurse -Filter $m -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $hit) { throw "Thieu $m trong ban publish" }
    Write-Host ("co: " + $hit.FullName.Substring($appDir.Length + 1))
}
$whisperNative = Get-ChildItem $appDir -Recurse -Filter 'whisper.dll' | ForEach-Object { $_.FullName.Substring($appDir.Length + 1) }
if (-not $whisperNative) { throw 'Thieu whisper.dll (Whisper.net.Runtime)' }
$whisperNative | ForEach-Object { Write-Host "co: $_" }
$ort = Get-ChildItem $appDir -Recurse -Filter 'onnxruntime.dll' | Select-Object -First 1
Write-Host ("onnxruntime.dll ban " + $ort.VersionInfo.FileVersion)

# 4) Chan model / khoa / log lot vao goi.
$bad = Get-ChildItem $stage -Recurse -File | Where-Object {
    $_.Extension -in @('.onnx', '.bin', '.gguf', '.log', '.jsonl') -or $_.Name -match 'key'
}
if ($bad) { $bad | ForEach-Object { Write-Host "CAM: $($_.FullName)" }; throw 'Co file model/khoa/log trong goi' }

# 5) Microsoft Visual C++ Redistributable x64 (ban moi nhat, tai tu Microsoft).
#    Dong kem nguyen bo cai vc_redist.x64.exe theo dieu khoan cua Microsoft; HUONG-DAN.txt bao chay no truoc.
$vcCache = Join-Path $art 'vc_redist.x64.exe'
if (-not (Test-Path $vcCache) -and -not $SkipVcRedistDownload) {
    Write-Host 'Tai vc_redist.x64.exe tu https://aka.ms/vs/17/release/vc_redist.x64.exe'
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing 'https://aka.ms/vs/17/release/vc_redist.x64.exe' -OutFile $vcCache
}
if (-not (Test-Path $vcCache)) { throw 'Chua co vc_redist.x64.exe' }
$sig = Get-AuthenticodeSignature $vcCache
if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'Microsoft Corporation') {
    throw "vc_redist.x64.exe khong co chu ky Microsoft hop le ($($sig.Status))"
}
Write-Host ("vc_redist.x64.exe ban " + (Get-Item $vcCache).VersionInfo.ProductVersion)
Copy-Item $vcCache (Join-Path $stage 'vc_redist.x64.exe')

# 6) Huong dan tieng Viet (UTF-8 co BOM de Notepad doc dung).
$tpl = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'dong-goi\HUONG-DAN.txt'), [Text.Encoding]::UTF8)
$tpl = ($tpl -replace "`r?`n", "`r`n")
$tpl = $tpl.Replace('{NGAY}', (Get-Date -Format 'dd/MM/yyyy')).Replace('{COMMIT}', $sha)
[IO.File]::WriteAllText((Join-Path $stage 'HUONG-DAN.txt'), $tpl, (New-Object Text.UTF8Encoding($true)))

# 7) Nen zip.
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
$size = (Get-Item $zip).Length
$unz = (Get-ChildItem $stage -Recurse -File | Measure-Object Length -Sum).Sum
Write-Host ("ZIP: $zip")
Write-Host ("Kich thuoc zip: {0:N1} MB ({1} byte); giai nen: {2:N1} MB" -f ($size / 1MB), $size, ($unz / 1MB))
