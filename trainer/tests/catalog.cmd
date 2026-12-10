@echo off
rem Julia's Trainer Mod Loader, by edupode. Builds and runs the mod catalog's console check (exit code = failures).
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "OUT=%TEMP%\jtml-catalog-harness.exe"
"%CSC%" /nologo /target:exe /platform:x64 /optimize+ /out:"%OUT%" /reference:System.Core.dll /reference:System.Numerics.dll ^
  "%~dp0..\launcher\Catalog.cs" "%~dp0..\launcher\Ed25519.cs" "%~dp0CatalogHarness.cs"
if errorlevel 1 exit /b 100
set "JTML_REPO=%~dp0.."
"%OUT%"
