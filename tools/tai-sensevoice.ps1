# Moc 3: tai model SenseVoice-Small (tu chuyen tu trong so chinh thuc) tu GitHub Release cong khai
# cuongct87/subio-models, ban sensevoice-small-int8-v1, vao %LOCALAPPDATA%\Subio\models\sensevoice-small.
# Khong can dang nhap GitHub. Kiem SHA-256 theo ma ghi cung duoi day (giong trong app, SenseVoiceModel).
# App tu tai lan dau; script nay chi de tai truoc / tai lai bang tay.
# Chi dung ky tu ASCII (PowerShell 5 doc file .ps1 theo ANSI).
# Chay: powershell -NoProfile -ExecutionPolicy Bypass -File tools\tai-sensevoice.ps1
$ErrorActionPreference = 'Stop'
$base = 'https://github.com/cuongct87/subio-models/releases/download/sensevoice-small-int8-v1/'
$files = [ordered]@{
  'tokens.txt'      = 'f449eb28dc567533d7fa59be34e2abca8784f771850c78a47fb731a31429a1dc'
  'model.int8.onnx' = 'c71f0ce00bec95b07744e116345e33d8cbbe08cef896382cf907bf4b51a2cd51'
}
$extra = 'SHA256SUMS.txt', 'NGUON-GOC.txt', 'MODEL_LICENSE-FunASR.txt'
$dst = Join-Path $env:LOCALAPPDATA 'Subio\models\sensevoice-small'
New-Item -ItemType Directory -Force -Path $dst | Out-Null
$ProgressPreference = 'SilentlyContinue'  # Invoke-WebRequest chay rat cham khi hien thanh tien trinh
foreach ($name in $files.Keys) {
  $path = Join-Path $dst $name
  if ((Test-Path $path) -and (Get-FileHash $path -Algorithm SHA256).Hash.ToLowerInvariant() -eq $files[$name]) {
    Write-Host "  $name da co, SHA-256 khop"
    continue
  }
  Write-Host "Tai $name ..."
  $part = "$path.part"
  Invoke-WebRequest -Uri ($base + $name) -OutFile $part -UseBasicParsing
  $actual = (Get-FileHash $part -Algorithm SHA256).Hash.ToLowerInvariant()
  if ($actual -ne $files[$name]) { Remove-Item $part -Force; throw "Sai SHA-256: $name (nhan $actual)" }
  Move-Item $part $path -Force
  Write-Host "  $name SHA-256 khop"
}
foreach ($name in $extra) { Invoke-WebRequest -Uri ($base + $name) -OutFile (Join-Path $dst $name) -UseBasicParsing }
Write-Host "Xong: $dst"
