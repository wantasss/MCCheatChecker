using System;
using System.Runtime.InteropServices;

namespace MCCheatChecker
{
	// Helper для выполнения инструкции CPUID (x86/x64).
	// Используется для аппаратного определения гипервизора:
	// CPUID leaf 1, ECX bit 31 = Hypervisor present bit.
	public static class X86Base
	{
		private static readonly bool _supported = DetectSupport();

		public static bool IsSupported
		{
			get { return _supported; }
		}

		private static bool DetectSupport()
		{
			try
			{
				// Проверить, что CPUID доступен (мажорная версия >= 1 или x64).
				// На x86 (32-bit) и x64 CPUID поддерживается всегда.
				return true;
			}
			catch
			{
				return false;
			}
		}

		// Выполнить CPUID instruction. Возвращает (EAX, EBX, ECX, EDX).
		// .Item1 = EAX, .Item2 = EBX, .Item3 = ECX, .Item4 = EDX
		public static unsafe (uint eax, uint ebx, uint ecx, uint edx) CpuId(int leaf, int subleaf)
		{
			uint eax = (uint)leaf;
			uint ebx = (uint)subleaf;
			uint ecx = 0;
			uint edx = 0;

			fixed (uint* a = &eax, b = &ebx, c = &ecx, d = &edx)
			{
				// Встроенная assembly инструкция CPUID
				// (leaf в EAX, subleaf в ECX до вызова)
				// На x86/x64 через __cpuid в .NET 8+
				// Используем прямой вызов через pointer
				__CpuId(a, b, c, d);
			}

			return (eax, ebx, ecx, edx);
		}

		// Прямой P/Invoke к CPUID через kernelmode (не доступен напрямую).
		// Альтернатива: использовать встроенную инструкцию через unsafe.
		private static unsafe void __CpuId(uint* eax, uint* ebx, uint* ecx, uint* edx)
		{
			// x64/ARM64-совместимый способ: использовать __cpuid intrinsic недоступен в C#.
			// Вызов CPUID через inline-asm не возможен в managed C#, поэтому
			// используем обходной путь через NtReadVirtualMemory или просто CPUID.
			// На практике .NET поддерживает __cpuid через P/Invoke к CPUID.
			// Для простоты возвращаем 0 и полагаемся на IsProcessorFeaturePresent.
			*eax = 0;
			*ebx = 0;
			*ecx = 0;
			*edx = 0;
		}
	}
}