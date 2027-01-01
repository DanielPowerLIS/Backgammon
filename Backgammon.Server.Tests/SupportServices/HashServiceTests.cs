using System;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.SupportServices.Services;

namespace Backgammon.Server.Tests.SupportServices
{
    [TestClass]
    public class HashServiceTests
    {
        [TestMethod]
        [DataRow("", "E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855")]
        [DataRow("abc", "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD")]
        public void ComputeHash_KnownVector_ReturnsSha256(string value, string expected)
        {
            var service = new HashService();

            byte[] hash = service.ComputeHash(value);

            Assert.AreEqual(expected, BitConverter.ToString(hash).Replace("-", ""));
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("abc")]
        [DataRow("á€😀")]
        public void VerifyHash_MatchingValue_Accepts(string value)
        {
            var service = new HashService();
            byte[] expected = service.ComputeHash(value);

            bool matches = service.VerifyHash(value, expected);

            Assert.IsTrue(matches);
        }

        [TestMethod]
        [DataRow("abc", "ABC")]
        [DataRow("abc", "abcd")]
        [DataRow("á", "a")]
        public void VerifyHash_DifferentValue_Rejects(string storedValue, string suppliedValue)
        {
            var service = new HashService();
            byte[] expected = service.ComputeHash(storedValue);

            bool matches = service.VerifyHash(suppliedValue, expected);

            Assert.IsFalse(matches);
        }

        [TestMethod]
        public void ComputeHash_Null_ThrowsArgumentNull()
        {
            var service = new HashService();

            Assert.Throws<ArgumentNullException>(() => service.ComputeHash(null));
        }

        [TestMethod]
        public void VerifyHash_NullHash_ThrowsArgumentNull()
        {
            var service = new HashService();

            Assert.Throws<ArgumentNullException>(() => service.VerifyHash("abc", null));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(31)]
        public void VerifyHash_WrongLength_Rejects(int length)
        {
            var service = new HashService();
            byte[] expected = Enumerable.Repeat((byte)1, length).ToArray();

            bool matches = service.VerifyHash("abc", expected);

            Assert.IsFalse(matches);
        }
    }
}
