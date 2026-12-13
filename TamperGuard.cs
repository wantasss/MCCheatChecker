using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace MCCheatChecker
{
    public static class TamperGuard
    {
        [DllImport("kernel32.dll")]
        private static extern bool IsDebuggerPresent();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool CheckRemoteDebuggerPresent(IntPtr hProcess, ref bool debuggerPresent);

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(int SystemInformationClass, IntPtr SystemInformation, int SystemInformationLength, ref int ReturnLength);

        public static bool IsDebuggerAttached()
        {
            if (IsDebuggerPresent()) return true;
            try
            {
                bool remoteDebug = false;
                CheckRemoteDebuggerPresent(Process.GetCurrentProcess().Handle, ref remoteDebug);
                return remoteDebug;
            }
            catch { return false; }
        }

        public static bool VerifyIntegrity(byte[] expectedHash)
        {
            try
            {
                string path = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (!File.Exists(path)) return false;
                byte[] bytes = File.ReadAllBytes(path);
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(bytes);
                    if (hash.Length != expectedHash.Length) return false;
                    int r = 0;
                    for (int i = 0; i < hash.Length; i++) r |= hash[i] ^ expectedHash[i];
                    return r == 0;
                }
            }
            catch { return false; }
        }

        public static bool IsProcessTampered()
        {
            try
            {
                if (IsDebuggerPresent()) return true;
                bool remoteDebug = false;
                CheckRemoteDebuggerPresent(Process.GetCurrentProcess().Handle, ref remoteDebug);
                return remoteDebug;
            }
            catch { return false; }
        }
    }
}