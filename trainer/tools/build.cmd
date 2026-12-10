@echo off
rem Julia's Trainer Mod Loader, by edupode. Builds target\CatalogTool.exe (the catalog's signing tool).
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%~dp0..\target" mkdir "%~dp0..\target"
"%CSC%" /nologo /target:exe /platform:x64 /optimize+ /out:"%~dp0..\target\CatalogTool.exe" /reference:System.Core.dll /reference:System.Numerics.dll ^
  "%~dp0..\launcher\Catalog.cs" "%~dp0..\launcher\Ed25519.cs" "%~dp0CatalogTool.cs"
if errorlevel 1 exit /b 1
echo Built: target\CatalogTool.exe
