

using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.SupportServices
{
    [TestClass]
    public class GuestUsernameGeneratorTests
    {
        private const int PrefixLength = 5;
        private const int DigitCount = 5;

        [TestMethod]
        [DataRow(new byte[] { 0, 0, 0, 0, 0 }, "Guest00000")]
        [DataRow(new byte[] { 9, 9, 9, 9, 9 }, "Guest99999")]
        [DataRow(new byte[] { 0, 1, 2, 3, 4 }, "Guest01234")]
        [DataRow(new byte[] { 15, 9, 20, 38, 41 }, "Guest59081")]
        [DataRow(new byte[] { 249, 5, 4, 3, 2 }, "Guest95432")]
        public void Generate_ValidSamples_PreservesDigitOrderAndLeadingZeros(byte[] samples, string expected)
        {
            var generator = new GuestUsernameGenerator();
            var remaining = new Queue<byte>(samples);

            string username = generator.Generate(buffer => buffer[0] = remaining.Dequeue());

            Assert.AreEqual((expected, 0), (username, remaining.Count));
        }

        [TestMethod]
        [DataRow(new byte[] { 250, 1, 2, 3, 4, 5 }, "Guest12345")]
        [DataRow(new byte[] { 255, 1, 2, 3, 4, 5 }, "Guest12345")]
        [DataRow(new byte[] { 0, 250, 255, 1, 2, 3, 4 }, "Guest01234")]
        public void Generate_SampleOutsideAcceptedRange_ReplacesSampleWithoutLosingDigit(byte[] samples, string expected)
        {
            var generator = new GuestUsernameGenerator();
            var remaining = new Queue<byte>(samples);

            string username = generator.Generate(buffer => buffer[0] = remaining.Dequeue());

            Assert.AreEqual((expected, 0), (username, remaining.Count));
        }

        [TestMethod]
        public void Generate_ValidCall_ReturnsUsernameWithGuestPrefix()
        {
            var usernameGenerator = new GuestUsernameGenerator();

            string username = usernameGenerator.Generate();

            Assert.IsTrue(username.StartsWith("Guest"));
        }

        [TestMethod]
        public void Generate_ValidCall_ReturnsFiveDigitsAfterPrefix()
        {
            var usernameGenerator = new GuestUsernameGenerator();

            string username = usernameGenerator.Generate();
            bool containsOnlyDigits = username.Length == PrefixLength + DigitCount;

            for (int index = PrefixLength; index < username.Length; index++)
            {
                if (username[index] < '0' || username[index] > '9')
                {
                    containsOnlyDigits = false;
                }
            }

            Assert.IsTrue(containsOnlyDigits);
        }
    }
}
