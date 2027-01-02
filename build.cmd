@echo off
cd /d "%~dp0"
if not exist build mkdir build
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /platform:x64 /win32icon:pad1.ico /resource:pad0.ico,off /resource:pad1.ico,on /out:build\Entrain.exe App.cs
if errorlevel 1 exit /b 1
start "" /wait build\Entrain.exe --test
if errorlevel 1 exit /b 1
start "" /wait build\Entrain.exe --preview preview.png
if errorlevel 1 exit /b 1
start "" /wait build\Entrain.exe --guide guide.png
if errorlevel 1 exit /b 1
start "" /wait build\Entrain.exe --xbox xbox.png
if errorlevel 1 exit /b 1
for %%i in (guide xbox preview) do (
  start "" /wait build\Entrain.exe --render en %%i-en.png
  if errorlevel 1 exit /b 1
)
