#include <windows.h>
#include <stdint.h>

// CPUID instruction wrapper for P/Invoke
// Executes CPUID with leaf in EAX, returns EAX/EBX/ECX/EDX
__declspec(dllexport) void cpuid_execute(uint32_t leaf, uint32_t subleaf, uint32_t* eax, uint32_t* ebx, uint32_t* ecx, uint32_t* edx) {
    __asm__ volatile (
        "movd %1, %%eax\n\t"
        "movd %2, %%ecx\n\t"
        "xor %3, %3\n\t"
        "xor %4, %4\n\t"
        "cpuid\n\t"
        "movd %%eax, %0\n\t"
        "movd %%ebx, %1\n\t"
        "movd %%ecx, %2\n\t"
        "movd %%edx, %3\n\t"
        : "=m" (*eax), "=m" (*ebx), "=m" (*ecx), "=m" (*edx)
        : "m" (leaf), "m" (subleaf), "m" (*eax), "m" (*ebx)
        : "eax", "ebx", "ecx", "edx"
    );
}

// Alternative: pass subleaf in ECX for leaf >= 0x4
__declspec(dllexport) void cpuid_execute_ext(uint32_t leaf, uint32_t subleaf, uint32_t* eax, uint32_t* ebx, uint32_t* ecx, uint32_t* edx) {
    // For extended leaves, subleaf goes in ECX
    __asm__ volatile (
        "movd %1, %%eax\n\t"
        "movd %2, %%ecx\n\t"
        "xor %3, %3\n\t"
        "xor %4, %4\n\t"
        "cpuid\n\t"
        "movd %%eax, %0\n\t"
        "movd %%ebx, %1\n\t"
        "movd %%ecx, %2\n\t"
        "movd %%edx, %3\n\t"
        : "=m" (*eax), "=m" (*ebx), "=m" (*ecx), "=m" (*edx)
        : "m" (leaf), "m" (subleaf), "m" (*eax), "m" (*ebx)
        : "eax", "ebx", "ecx", "edx"
    );
}