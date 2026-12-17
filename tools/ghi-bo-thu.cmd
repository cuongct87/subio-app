@echo off
rem Moc 2 - ghi bo thu 4 ngon ngu tu Chrome. Nhay dup file nay de chay.
chcp 65001 >nul
set EXE=%~dp0Subio.Probe\bin\Release\net8.0-windows\Subio.Probe.exe
if not exist "%EXE%" (
  echo Chua build. Mo PowerShell trong thu muc subio va chay: dotnet build -c Release
  pause
  exit /b 1
)
"%EXE%" testset chrome 60
