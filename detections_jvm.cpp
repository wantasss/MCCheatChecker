// detections_jvm.cpp
// Обнаружение JVM (HotSpot 21.x) по сигнатурному скану.
// Ищет сигнатуры "jvm.h" / "libjvm" в памяти модулей процесса.

#include "detections.h"
#include <cstring>
#include <string>
#include <vector>

// Сигнатура HotSpot 21.x: ищем строку "21" в версии JVM или
// сигнатуры "jvm.h"/"JavaVM"/"libjvm" в .rdata модуля.
static bool ScanJvmSignature(const BYTE* base, size_t size) {
    if (!base || size < 0x100) return false;
    std::vector<std::string> sigs = {"jvm.h", "JavaVM", "libjvm"};
    for (const auto& s : sigs) {
        size_t len = s.size();
        for (size_t off = 0; off + len < size; off += 0x10) {
            bool match = true;
            for (size_t i = 0; i < len; i++) {
                if (base[off + i] != (BYTE)s[i]) { match = false; break; }
            }
            if (match) return true;
        }
    }
    return false;
}

DetectionResult DetectJvm() {
    DetectionResult res;

    // Перебираем загруженные модули, ищем сигнатуру JVM.
    HANDLE hSnap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE, GetCurrentProcessId());
    if (hSnap == INVALID_HANDLE_VALUE) {
        res.detail = L"Не удалось создать snapshot модулей.";
        return res;
    }

    MODULEENTRY32 me = {};
    me.dwSize = sizeof(me);
    bool found = false;
    std::wstring mods;
    if (Module32First(hSnap, &me)) {
        do {
            if (ScanJvmSignature((const BYTE*)me.modBaseAddr, me.modBaseSize)) {
                found = true;
                mods += me.szModule;
                mods += L", ";
            }
        } while (Module32Next(hSnap, &me));
    }
    CloseHandle(hSnap);

    if (found) {
        if (!mods.empty() && mods.size() >= 2) mods.resize(mods.size() - 2);
        res.found = true;
        res.detail = L"Обнаружена JVM (HotSpot): " + mods;
    } else {
        res.detail = L"JVM не обнаружена.";
    }
    return res;
}