@echo off
rem Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer
rem Builds everything: the cheats DLL (Rust, cargo) and JuliasTrainerModLoader.exe (also copied as XboxGameTrainer.exe, the name older launchers fetch) with the DLL inside it (Windows' own C# compiler).
rem Needs Rust (https://rustup.rs, with the MSVC build tools). Keep the credits (LICENSE, section 7(b)).
setlocal
cd /d "%~dp0"
cargo build --release -p victory-cheats || exit /b 1
call launcher\build.cmd target\release\victory_cheats.dll JuliasTrainerModLoader.exe || exit /b 1
copy /y JuliasTrainerModLoader.exe XboxGameTrainer.exe >nul
copy /y target\release\victory_cheats.dll victory_cheats.dll >nul
echo.
echo Done: JuliasTrainerModLoader.exe (the DLL is inside it, also as XboxGameTrainer.exe) and victory_cheats.dll
