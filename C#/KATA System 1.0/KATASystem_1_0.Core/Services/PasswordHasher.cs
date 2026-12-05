using System.Security.Cryptography;

namespace KATASystem_1_0.Core.Services
{
    /// <summary>
    /// تشفير كلمات المرور PBKDF2-SHA256. الصيغة: PBKDF2$التكرارات$salt(base64)$hash(base64).
    /// عدد التكرارات محفوظ داخل الهاش، فيمكن رفعه مستقبلاً وتُحدَّث الكلمات القديمة تلقائياً عند الدخول.
    /// </summary>
    public static class PasswordHasher
    {
        public const int CurrentIterations = 210_000;
        private const int SaltSize = 16, HashSize = 32;

        public static string Hash(string password, int iterations = CurrentIterations)
        {
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashSize);
            return $"PBKDF2${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
        }

        public static bool Verify(string password, string stored, out bool needsRehash)
        {
            needsRehash = false;
            var parts = (stored ?? string.Empty).Split('$');
            if (parts.Length != 4 || parts[0] != "PBKDF2" || !int.TryParse(parts[1], out var iterations) || iterations < 1000) return false;
            try
            {
                var salt = Convert.FromBase64String(parts[2]);
                var expected = Convert.FromBase64String(parts[3]);
                var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
                var ok = CryptographicOperations.FixedTimeEquals(actual, expected);
                needsRehash = ok && iterations < CurrentIterations;
                return ok;
            }
            catch (FormatException) { return false; }
        }
    }
}
