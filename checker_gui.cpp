// checker_gui.cpp
// GUI "Чекер" — WinAPI, без зависимостей
// Компиляция: g++ -mwindows -o checker_gui.exe checker_gui.cpp

#define UNICODE
#define _UNICODE
#include <windows.h>
#include <string>
#include "detections.h"

HWND g_hStatus = NULL;

void OnCheck() {
    std::wstring report = RunAllDetections();
    SetWindowTextW(g_hStatus, report.c_str());
}

LRESULT CALLBACK WndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    switch (msg) {
    case WM_COMMAND:
        if (LOWORD(wParam) == 1) {
            OnCheck();
        }
        return 0;
    }
    return DefWindowProc(hwnd, msg, wParam, lParam);
}

int WINAPI WinMain(HINSTANCE hInstance, HINSTANCE hPrev, LPSTR lpCmd, int nCmd) {
    WNDCLASS wc = {};
    wc.lpfnWndProc = WndProc;
    wc.hInstance = hInstance;
    wc.lpszClassName = L"CheckerClass";
    wc.hbrBackground = (HBRUSH)COLOR_WINDOW;
    RegisterClass(&wc);

    HWND hwnd = CreateWindowEx(0, wc.lpszClassName, L"Чекер",
                               WS_OVERLAPPEDWINDOW & ~(WS_THICKFRAME | WS_MAXIMIZEBOX),
                               CW_USEDEFAULT, CW_USEDEFAULT, 420, 320,
                               NULL, NULL, hInstance, NULL);

    // Кнопка
    CreateWindow(L"BUTTON", L"Проверить",
                  WS_CHILD | WS_VISIBLE | BS_FLAT,
                  100, 160, 220, 40, hwnd, (HMENU)1, hInstance, NULL);

    // Статус
    g_hStatus = CreateWindow(L"STATIC", L"Готов к проверке",
                              WS_CHILD | WS_VISIBLE | SS_CENTER,
                              50, 220, 320, 30, hwnd, (HMENU)100, hInstance, NULL);

    ShowWindow(hwnd, SW_SHOW);

    // Цикл сообщений: держим окно открытым, пока пользователь не закроет его.
    MSG msg = {};
    while (GetMessage(&msg, NULL, 0, 0) > 0) {
        TranslateMessage(&msg);
        DispatchMessage(&msg);
    }
    return (int)msg.wParam;
}