@echo off
rem Builds JuliasTrainerModLoader.exe with the C# compiler that ships with Windows, the trainer DLL inside it.
rem   build.cmd <path to victory_cheats.dll> [out.exe]
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo The .NET Framework 4 C# compiler was not found.
  exit /b 1
)
if "%~1"=="" (
  echo Usage: build.cmd ^<victory_cheats.dll^> [out.exe]
  exit /b 1
)
set "OUT=%~2"
if "%OUT%"=="" set "OUT=%~dp0..\JuliasTrainerModLoader.exe"
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:"%~dp0icon.ico" /out:"%OUT%" ^
  /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll ^
  /reference:System.Management.dll /reference:System.IO.Compression.dll /reference:System.Numerics.dll ^
  "/resource:%~1,victory_cheats.dll" "%~dp0*.cs"
if errorlevel 1 exit /b 1
echo Built: "%OUT%"
