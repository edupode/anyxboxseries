@echo off
rem Xbox Game Trainer, by edupode: https://github.com/edupode/Xbox-game-trainer
rem Builds everything: the cheats DLL (Rust, cargo) and XboxGameTrainer.exe with the DLL inside it (Windows' own C# compiler).
rem Needs Rust (https://rustup.rs, with the MSVC build tools). Keep the credits (LICENSE, section 7(b)).
setlocal
cd /d "%~dp0"
cargo build --release -p victory-cheats || exit /b 1
call launcher\build.cmd target\release\victory_cheats.dll XboxGameTrainer.exe || exit /b 1
copy /y target\release\victory_cheats.dll victory_cheats.dll >nul
echo.
echo Done: XboxGameTrainer.exe (the DLL is inside it) and victory_cheats.dll
