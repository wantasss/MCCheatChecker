using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace MCCheatChecker
{
    public static class SecureStorage
    {
        private static readonly byte[] _entropy = new byte[]
            { 0x4D, 0x43, 0x43, 0x43, 0x4B, 0x43, 0x48, 0x54 };

        public static string Encrypt(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return string.Empty;
            try
            {
                byte[] encrypted = ProtectedData.Protect(
                    Encoding.UTF8.GetBytes(plainText),
                    _entropy,
                    DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(encrypted);
            }
            catch
            {
                return Convert.ToBase64String(
                    Encoding.UTF8.GetBytes(plainText));
            }
        }

        public static string Decrypt(string cipherText)
        {
            if (string.IsNullOrEmpty(cipherText)) return string.Empty;
            try
            {
                byte[] data = Convert.FromBase64String(cipherText);
                byte[] decrypted = ProtectedData.Unprotect(data, _entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(decrypted);
            }
            catch
            {
                return Encoding.UTF8.GetString(
                    Convert.FromBase64String(cipherText));
            }
        }

        public static string Hash(string input)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] inputBytes = Encoding.UTF8.GetBytes(input);
                byte[] hashBytes = sha256.ComputeHash(inputBytes);
                return Convert.ToBase64String(hashBytes);
            }
        }

        public static bool VerifyHash(string input, string expectedHash)
        {
            string actualHash = Hash(input);
            return string.Equals(actualHash, expectedHash, StringComparison.Ordinal);
        }
    }
}