// detections.h
// Модуль обнаружений для "MCCheatChecker".
// Все проверки возвращют структуру DetectionResult с флагом и описанием.

#ifndef DETECTIONS_H
#define DETECTIONS_H

#define UNICODE
#define _UNICODE

#include <windows.h>
#include <tlhelp32.h>
#include <string>

struct DetectionResult {
    bool found;          // true = обнаружено (срабатывание проверки)
    std::wstring detail; // человекочитаемое описание / список элементов

    DetectionResult() : found(false), detail() {}
};

// --- Проверки -------------------------------------------------------------

// 1. Обнаружение загруженных DLL (snapshot модулей текущего процесса).
DetectionResult DetectLoadedDlls();

// 2. Проверка перехвата экспортов: JNI_OnLoad, Java_b_Boot_reg,
//    unloadThreadEntryDirect. Ищет подмену первых байтов (jmp/rel) в теле.
DetectionResult DetectHookedExports();

// 3. Мониторинг импортов: LoadLibraryExW, CreateThread, VirtualProtect,
//    SetWindowDisplayAffinity (检测 WDA_EXCL / анти-скриншот).
DetectionResult DetectMonitoredImports();

// 4. OpenGL-рендер: наличие opengl32.dll и разрешение glBegin/glEnd.
DetectionResult DetectOpenGL();

// 5. Сетевое прослушивание: активные TCP-соединения процесса.
DetectionResult DetectNetwork();

// 6. JVM: поиск HotSpot 21.x по сигнатурному скану памяти модулей.
DetectionResult DetectJvm();

// Запуск всех проверок и свод отчёта в одну строку.
std::wstring RunAllDetections();

#endif // DETECTIONS_H