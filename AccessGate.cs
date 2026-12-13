using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace MCCheatChecker
{
    public static class AccessGate
    {
        private const string RegistryKeyPath = @"Software\MCCheatChecker";
        private const string RegistryValueName = "AccessHash";
        private const string DpapiSalt = "MCC::salt::v1";

        public static bool CheckAccess(string password)
        {
            if (string.IsNullOrEmpty(password)) return false;

            try
            {
                string currentHash = DeriveGate(password);
                if (string.IsNullOrEmpty(currentHash)) return false;

                string storedHash = GetStoredHash();
                if (string.IsNullOrEmpty(storedHash))
                {
                    SaveStoredHash(currentHash);
                    return true;
                }

                return ConstantTimeEquals(currentHash, storedHash);
            }
            catch
            {
                return false;
            }
        }

        private static void SaveStoredHash(string hash)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RegistryKeyPath))
                {
                    key?.SetValue(RegistryValueName, hash, RegistryValueKind.String);
                }
            }
            catch { }
        }

        private static string GetStoredHash()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath))
                {
                    return key?.GetValue(RegistryValueName)?.ToString() ?? string.Empty;
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string DeriveGate(string password)
        {
            try
            {
                byte[] key = ProtectedData.Unprotect(
                    ProtectedData.Protect(Encoding.UTF8.GetBytes(DpapiSalt), null, DataProtectionScope.LocalMachine),
                    null, DataProtectionScope.LocalMachine);

                using (var hmac = new HMACSHA256(key))
                {
                    return Convert.ToHexString(hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(password)));
                }
            }
            catch
            {
                using (var sha = SHA256.Create())
                {
                    return Convert.ToHexString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(password)));
                }
            }
        }

        private static bool ConstantTimeEquals(string a, string b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;

            int result = 0;
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                char ca = i < a.Length ? a[i] : '\0';
                char cb = i < b.Length ? b[i] : '\0';
                result |= ca ^ cb;
            }

            return result == 0;
        }
    }
}