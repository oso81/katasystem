using KATASystem_1_0.Core.Services;

namespace KATASystem_1_0.Tests.Unit
{
    [TestClass]
    public class PasswordHasherTests
    {
        [TestMethod]
        public void Hash_And_Verify_SucceedsWithCorrectPassword_AndUsesUniqueSalts()
        {
            var h1 = PasswordHasher.Hash("KATA@2026!");
            var h2 = PasswordHasher.Hash("KATA@2026!");

            Assert.AreNotEqual(h1, h2, "Every hash call must generate a unique cryptographic salt.");
            Assert.IsTrue(h1.StartsWith($"PBKDF2${PasswordHasher.CurrentIterations}$", StringComparison.Ordinal));

            Assert.IsTrue(PasswordHasher.Verify("KATA@2026!", h1, out var rehash1));
            Assert.IsFalse(rehash1);

            Assert.IsFalse(PasswordHasher.Verify("WrongPassword", h1, out var rehashWrong));
            Assert.IsFalse(rehashWrong);
        }

        [TestMethod]
        public void Verify_SignalsNeedsRehash_ForOlderLowerIterationHashes()
        {
            // نفس صيغة المستخدم الافتراضي Seed Admin (100,000 تكرار < 210,000 الحالي)
            var legacyHash = PasswordHasher.Hash("Admin@123", iterations: 100_000);

            Assert.IsTrue(PasswordHasher.Verify("Admin@123", legacyHash, out var needsRehash));
            Assert.IsTrue(needsRehash, "Legacy iteration count should trigger transparent upgrade on next login.");
        }

        [TestMethod]
        public void Verify_SeededAdminPassword_Matches()
        {
            const string seededAdminHash = "PBKDF2$100000$S0FUQVNZU1RTQUxUMDEyMw==$VW0eplQU6LYdoPgzl7O5nqNzgGsFkX1IO+gmPcHuWc4=";
            Assert.IsTrue(PasswordHasher.Verify("Admin@123", seededAdminHash, out var needsRehash));
            Assert.IsTrue(needsRehash);
            Assert.IsFalse(PasswordHasher.Verify("admin123", seededAdminHash, out _));
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("plain-text-password")]
        [DataRow("PBKDF2$500$AAAA$BBBB")]              // iterations < 1000 rejected
        [DataRow("PBKDF2$210000$not-valid-base64$==")] // invalid Base64 safely rejected
        [DataRow("MD5$210000$AAAA$BBBB")]              // wrong algorithm prefix
        public void Verify_RejectsMalformedHashesSafely(string malformed)
        {
            Assert.IsFalse(PasswordHasher.Verify("anything", malformed, out var needsRehash));
            Assert.IsFalse(needsRehash);
        }
    }
}
