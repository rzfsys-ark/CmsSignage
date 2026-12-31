@echo off
title Build CmsSignage desktop apps (VB.NET)
cd /d "%~dp0"

where dotnet >nul 2>&1
if errorlevel 1 (
  echo.
  echo .NET SDK was not found.
  echo Install the free .NET 8 SDK from https://dotnet.microsoft.com/download
  echo ^(or open CmsSignage.sln in Visual Studio 2022 and press F5^).
  echo.
  pause
  exit /b 1
)

echo Cleaning previous build outputs ^(forces fresh XAML code generation^)...
for %%P in (CmsSignage.Core CmsSignage.Rendering CmsSignage.Sender CmsSignage.Receiver) do (
  if exist "src\%%P\obj" rd /s /q "src\%%P\obj"
  if exist "src\%%P\bin" rd /s /q "src\%%P\bin"
)

echo Building CmsSignage Sender...
dotnet publish src\CmsSignage.Sender\CmsSignage.Sender.vbproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist\Sender
if errorlevel 1 goto :failed

echo.
echo Building CmsSignage Receiver...
dotnet publish src\CmsSignage.Receiver\CmsSignage.Receiver.vbproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist\Receiver
if errorlevel 1 goto :failed

echo.
echo ============================================================
echo  Done! Your apps are in:
echo    dist\Sender\CmsSignage.Sender.exe
echo    dist\Receiver\CmsSignage.Receiver.exe
echo.
echo  Copy CmsSignage.Receiver.exe to each display PC.
echo  On a PC run the hub (..\start-cmssignage.bat) and enter
echo  its IP in both apps.
echo ============================================================
pause
exit /b 0

:failed
echo.
echo Build failed - see errors above.
pause
exit /b 1
