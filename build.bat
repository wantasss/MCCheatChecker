@echo off
cd /d "C:\Users\Wanta\Desktop\MCCheatChecker"

echo ======================================
echo СБОРКА MCCheatChecker.exe
echo ======================================

dotnet build -c Release --nologo

if %ERRORLEVEL% EQU 0 (
    echo.
    echo КОПИРУЮ НА РАБОЧИЙ СТОЛ...
    copy /Y "bin\Release\MCCheatChecker.exe" "C:\Users\Wanta\Desktop\"
    echo ГОТОВО! Файл на рабочем столе.
) else (
    echo ОШИБКА СБОРКИ!
)

pause