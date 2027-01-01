using System;
using System.Security.Cryptography;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.SupportServices.Services;

namespace Backgammon.Server.Tests.SupportServices
{
    [TestClass]
    public class PasswordHashServiceTests
    {
        [TestMethod]
        public void HashPassword_ValidPassword_UsesExpectedFormat()
        {
            var service = new PasswordHashService();

            string storedHash = service.HashPassword("correct horse battery staple");

            Assert.StartsWith("PBKDF2-SHA256$600000$", storedHash);
        }

        [TestMethod]
        public void HashPassword_SamePassword_UsesNewSalt()
        {
            var service = new PasswordHashService();

            string firstHash = service.HashPassword("same password");
            string secondHash = service.HashPassword("same password");

            Assert.AreNotEqual(firstHash, secondHash);
        }

        [TestMethod]
        public void VerifyPassword_CorrectPassword_Accepts()
        {
            var service = new PasswordHashService();
            string storedHash = CreateStoredHash("right password");

            bool verified = service.VerifyPassword("right password", storedHash);

            Assert.IsTrue(verified);
        }

        [TestMethod]
        public void VerifyPassword_WrongPassword_Rejects()
        {
            var service = new PasswordHashService();
            string storedHash = CreateStoredHash("right password");

            bool verified = service.VerifyPassword("wrong password", storedHash);

            Assert.IsFalse(verified);
        }

        [TestMethod]
        public void VerifyPassword_NullPassword_Rejects()
        {
            var service = new PasswordHashService();

            bool verified = service.VerifyPassword(null, CreateStoredHash("right password"));

            Assert.IsFalse(verified);
        }

        [TestMethod]
        public void VerifyPassword_EmptyPassword_Rejects()
        {
            var service = new PasswordHashService();

            bool verified = service.VerifyPassword("", CreateStoredHash("right password"));

            Assert.IsFalse(verified);
        }

        [TestMethod]
        public void VerifyPassword_NullStoredHash_Rejects()
        {
            var service = new PasswordHashService();

            bool verified = service.VerifyPassword("password", null);

            Assert.IsFalse(verified);
        }

        [TestMethod]
        public void VerifyPassword_EmptyStoredHash_Rejects()
        {
            var service = new PasswordHashService();

            bool verified = service.VerifyPassword("password", "");

            Assert.IsFalse(verified);
        }

        [TestMethod]
        [DataRow("garbage")]
        [DataRow("PBKDF2-SHA1$1$AQIDBAUGBwgJCgsMDQ4PEA==$AA==")]
        [DataRow("PBKDF2-SHA256$1$AQIDBAUGBwgJCgsMDQ4PEA==")]
        [DataRow("PBKDF2-SHA256$1$AQIDBAUGBwgJCgsMDQ4PEA==$AA==$extra")]
        [DataRow("PBKDF2-SHA256$many$AQIDBAUGBwgJCgsMDQ4PEA==$AA==")]
        [DataRow("PBKDF2-SHA256$0$AQIDBAUGBwgJCgsMDQ4PEA==$AA==")]
        [DataRow("PBKDF2-SHA256$-1$AQIDBAUGBwgJCgsMDQ4PEA==$AA==")]
        [DataRow("PBKDF2-SHA256$2000001$AQIDBAUGBwgJCgsMDQ4PEA==$AA==")]
        public void VerifyPassword_InvalidFormat_Rejects(string storedHash)
        {
            var service = new PasswordHashService();

            bool verified = service.VerifyPassword("password", storedHash);

            Assert.IsFalse(verified);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(33)]
        public void VerifyPassword_WrongHashLength_Rejects(int hashLength)
        {
            var service = new PasswordHashService();
            string salt = Convert.ToBase64String(new byte[16]);
            string hash = Convert.ToBase64String(new byte[hashLength]);
            string storedHash = "PBKDF2-SHA256$1$" + salt + "$" + hash;

            bool verified = service.VerifyPassword("password", storedHash);

            Assert.IsFalse(verified);
        }

        private static string CreateStoredHash(string password)
        {
            byte[] salt = new byte[16];
            using (var derivation = new Rfc2898DeriveBytes(password, salt, 1, HashAlgorithmName.SHA256))
            {
                byte[] hash = derivation.GetBytes(32);
                return "PBKDF2-SHA256$1$" + Convert.ToBase64String(salt) + "$" +
                    Convert.ToBase64String(hash);
            }
        }
    }
}
