@echo off
cd /d "%~dp0"
g++ -mwindows -o MCCheatChecker.exe checker_gui.cpp detections.cpp detections_jvm.cpp -lws2_32 -liphlpapi -lpsapi
if %ERRORLEVEL% EQU 0 (
    start MCCheatChecker.exe
) else (
    echo Ошибка сборки! Убедитесь, что MinGW установлен.
    pause
)