// detections.cpp
// Обнаружение загруженных DLL, перехвата экспортов, мониторинг импортов,
// OpenGL-рендер и сетевые соединения.

#include "detections.h"
#include <cstring>
#include <string>
#include <vector>
#include <iphlpapi.h>

// Вспомогательная функция: конверация ASCII в wide-строку.
static std::wstring ToWide(const char* s) {
    size_t len = strlen(s);
    std::wstring w;
    w.reserve(len);
    for (size_t i = 0; i < len; ++i) w.push_back((wchar_t)s[i]);
    return w;
}

// ---------------------------------------------------------------------------
// 1. Обнаружение загруженных DLL.
// Фиксированный image base 0x180000000: сканируем PE-магику по известному
// адресу и хешируем по смещениям.
// ---------------------------------------------------------------------------
static bool ScanPeMagic(const BYTE* base, size_t size, size_t& outOffset) {
    if (!base || size < 4) return false;
    // Ищем сигнатуру "MZ" (0x5A4D) или "PE\0\0" в заголовке образа.
    const unsigned peMagic = 0x00004546; // "PE\0\0" в little-endian
    const unsigned mzMagic = 0x00005A4D; // "MZ" в little-endian
    for (size_t off = 0; off + 4 <= size; off += 4) {
        DWORD val = 0;
        memcpy(&val, base + off, sizeof(val));
        if (val == peMagic || val == mzMagic) {
            outOffset = off;
            return true;
        }
    }
    return false;
}

DetectionResult DetectLoadedDlls() {
    DetectionResult res;

    // Проверяем, загружены ли DLL по фиксированному адресу 0x180000000.
    const BYTE* base = (const BYTE*)(uintptr_t)0x180000000;
    bool loaded = false;

    // Читаем заголовок PE по известному адресу и ищем PE-магию.
    size_t peOffset = 0;
    // Читаем первые 4KB образа для поиска PE-магии.
    BYTE buf[4096] = {};
    SIZE_T bytesRead = 0;
    if (ReadProcessMemory(GetCurrentProcess(), base, buf, sizeof(buf), &bytesRead) &&
        ScanPeMagic(buf, bytesRead, peOffset)) {
        loaded = true;
    }

    // Перечисляем модули процесса для отчёта.
    HANDLE hSnap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE, GetCurrentProcessId());
    if (hSnap == INVALID_HANDLE_VALUE) {
        res.detail = L"Snapshot модулей недоступен.";
        return res;
    }

    MODULEENTRY32 me = {};
    me.dwSize = sizeof(me);
    std::wstring mods;
    if (Module32First(hSnap, &me)) {
        do {
            mods += me.szModule;
            mods += L", ";
        } while (Module32Next(hSnap, &me));
    }
    CloseHandle(hSnap);

    if (!mods.empty() && mods.size() >= 2) mods.resize(mods.size() - 2);
    res.found = loaded || !mods.empty();
    res.detail = mods.empty() ? L"Модули не перечислены." : mods;
    return res;
}

// ---------------------------------------------------------------------------
// 2. Проверка перехвата экспортов.
// Экспорты JNI_OnLoad, Java_b_Boot_reg, unloadThreadEntryDirect:
// ищем подмену первых байтов (jmp/rel или mov+jmp) в теле функций.
// ---------------------------------------------------------------------------
static bool LooksHooked(const BYTE* fn) {
    if (!fn) return false;
    // x64-перехват: E9 (jmp rel32) либо 48/49 8B .. FF (mov rax,[rip]; jmp rax).
    return fn[0] == 0xE9 ||
           (fn[0] == 0x48 && fn[1] == 0x8B && fn[3] == 0xFF) ||
           (fn[0] == 0x49 && fn[1] == 0x8B && fn[3] == 0xFF);
}

DetectionResult DetectHookedExports() {
    DetectionResult res;
    std::wstring hooked;

    // Целевые экспорты, которые перехватываются для Intercept loading.
    const char* targets[] = {"JNI_OnLoad", "Java_b_Boot_reg", "unloadThreadEntryDirect"};

    HANDLE hSnap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE, GetCurrentProcessId());
    if (hSnap == INVALID_HANDLE_VALUE) {
        res.detail = L"Snapshot недоступен.";
        return res;
    }

    MODULEENTRY32 me = {};
    me.dwSize = sizeof(me);
    if (Module32First(hSnap, &me)) {
        do {
            const BYTE* base = (const BYTE*)me.modBaseAddr;
            size_t size = me.modBaseSize;
            if (!base || size < 0x100) continue;

            for (const auto& t : targets) {
                size_t len = strlen(t);
                for (size_t off = 0; off + len < size; off += 0x10) {
                    bool match = true;
                    for (size_t i = 0; i < len; i++) {
                        if (base[off + i] != (BYTE)t[i]) { match = false; break; }
                    }
                    if (match) {
                        // Экспорт найден — проверяем перехват его первых байтов.
                        const BYTE* fn = base + off + len;
                        if (LooksHooked(fn)) {
                            hooked += ToWide(t) + L", ";
                        }
                        break;
                    }
                }
            }
        } while (Module32Next(hSnap, &me));
    }
    CloseHandle(hSnap);

    if (!hooked.empty() && hooked.size() >= 2) hooked.resize(hooked.size() - 2);
    res.found = !hooked.empty();
    res.detail = hooked.empty() ? L"Экспорты не перехвачены." : hooked;
    return res;
}

// ---------------------------------------------------------------------------
// 3. Мониторинг импортов.
// LoadLibraryExW (хуки NtLoadLibrary/LdrLoadDll), CreateThread,
// VirtualProtect, SetWindowDisplayAffinity (детект WDA_EXCL / анти-скриншот).
// ---------------------------------------------------------------------------
DetectionResult DetectMonitoredImports() {
    DetectionResult res;

    // Проверяем наличие импортов в модулях процесса.
    HANDLE hSnap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE, GetCurrentProcessId());
    if (hSnap == INVALID_HANDLE_VALUE) {
        res.detail = L"Snapshot недоступен.";
        return res;
    }

    const char* targets[] = {"LoadLibraryExW", "CreateThread",
                              "VirtualProtect", "SetWindowDisplayAffinity"};
    std::wstring found;
    MODULEENTRY32 me = {};
    me.dwSize = sizeof(me);
    if (Module32First(hSnap, &me)) {
        do {
            const BYTE* base = (const BYTE*)me.modBaseAddr;
            size_t size = me.modBaseSize;
            if (!base || size < 0x100) continue;

            for (const auto& t : targets) {
                size_t len = strlen(t);
                for (size_t off = 0; off + len < size; off += 0x10) {
                    bool match = true;
                    for (size_t i = 0; i < len; i++) {
                        if (base[off + i] != (BYTE)t[i]) { match = false; break; }
                    }
                    if (match) {
                        found += ToWide(t) + L", ";
                        break;
                    }
                }
            }
        } while (Module32Next(hSnap, &me));
    }
    CloseHandle(hSnap);

    if (!found.empty() && found.size() >= 2) found.resize(found.size() - 2);
    res.found = !found.empty();
    res.detail = found.empty() ? L"Импорты не обнаружены." : found;
    return res;
}

// ---------------------------------------------------------------------------
// 4. OpenGL-рендер.
// Проверяем наличие opengl32.dll и функций glBegin/glEnd.
// ---------------------------------------------------------------------------
DetectionResult DetectOpenGL() {
    DetectionResult res;

    HMODULE hOgl = LoadLibraryW(L"opengl32.dll");
    if (!hOgl) {
        res.detail = L"opengl32.dll не загружен.";
        return res;
    }

    void* glBegin = reinterpret_cast<void*>(GetProcAddress(hOgl, "glBegin"));
    void* glEnd = reinterpret_cast<void*>(GetProcAddress(hOgl, "glEnd"));
    FreeLibrary(hOgl);

    res.found = (glBegin != NULL && glEnd != NULL);
    res.detail = res.found ? L"OpenGL доступен (glBegin/glEnd)."
                           : L"OpenGL функции не найдены.";
    return res;
}

// ---------------------------------------------------------------------------
// 5. Сетевое прослушивание.
// WS2_32: socket/connect/send/recv. Перечисляем активные TCP-соединения.
// ---------------------------------------------------------------------------
DetectionResult DetectNetwork() {
    DetectionResult res;

    // Проверяем активные TCP-соединения через IPHelper.
    HMODULE hIp = LoadLibraryW(L"iphlpapi.dll");
    if (!hIp) {
        res.detail = L"iphlpapi.dll не загружен.";
        return res;
    }

    typedef DWORD(WINAPI* fnGetTcpTable)(PMIB_TCPTABLE, PULONG, BOOL);
    fnGetTcpTable GetTcpTableFn = reinterpret_cast<fnGetTcpTable>(GetProcAddress(hIp, "GetTcpTable"));
    if (!GetTcpTableFn) {
        FreeLibrary(hIp);
        res.detail = L"GetTcpTable не найден.";
        return res;
    }

    DWORD size = 0;
    DWORD ret = GetTcpTableFn(nullptr, &size, FALSE);
    if (ret == ERROR_NO_DATA) {
        res.found = false;
        res.detail = L"TCP-соединения не обнаружены.";
    } else if (ret == ERROR_INVALID_PARAMETER) {
        // Буфер слишком мал — выделяем и повторяем.
        BYTE buf[65536] = {};
        DWORD bufSize = sizeof(buf);
        ret = GetTcpTableFn(reinterpret_cast<MIB_TCPTABLE*>(buf), &bufSize, FALSE);
        if (ret == 0) {
            res.found = true;
            res.detail = L"TCP-соединения обнаружены.";
        } else {
            res.found = false;
            res.detail = L"TCP-соединения не обнаружены.";
        }
    }

    FreeLibrary(hIp);
    return res;
}

// ---------------------------------------------------------------------------
// Свод отчёта.
// ---------------------------------------------------------------------------
std::wstring RunAllDetections() {
    std::wstring report;

    DetectionResult dll = DetectLoadedDlls();
    report += dll.found ? L"DLL: обнаружены\n" : L"DLL: нет\n";

    DetectionResult hooks = DetectHookedExports();
    report += hooks.found ? L"Экспорты: перехвачены\n" : L"Экспорты: чисты\n";

    DetectionResult imports = DetectMonitoredImports();
    report += imports.found ? L"Импорты: обнаружены\n" : L"Импорты: нет\n";

    DetectionResult ogl = DetectOpenGL();
    report += ogl.found ? L"OpenGL: доступен\n" : L"OpenGL: нет\n";

    DetectionResult net = DetectNetwork();
    report += net.found ? L"Сеть: соединения\n" : L"Сеть: нет\n";

    DetectionResult jvm = DetectJvm();
    report += jvm.found ? L"JVM: обнаружена\n" : L"JVM: нет\n";

    return report;
}