@echo off
rem Xbox Game Trainer, by edupode. Builds and runs the save editor's console check.
rem   tests\run.cmd <save-keys.txt> <a save's "0" file> [another save's "0" file]
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "OUT=%TEMP%\xgt-save-harness.exe"
pushd "%~dp0..\launcher"
"%CSC%" /nologo /target:exe /platform:x64 /optimize+ /out:"%OUT%" /reference:System.Core.dll ^
  SaveCodec.cs SaveMoney.cs SaveMore.cs SaveGrowth.cs SaveItems.cs SaveItemsData.cs SaveMapData.cs SaveProgress.cs ^
  SaveProgressData.cs SaveVehicles.cs SaveVehiclesData.cs SaveWeapons.cs SaveWorldProgress.cs SaveWorldProgressData.cs ^
  SaveTree.cs SaveCreator.cs SaveNamesData.cs "%~dp0SaveHarness.cs"
set "RC=%ERRORLEVEL%"
popd
if not "%RC%"=="0" exit /b %RC%
"%OUT%" %*
