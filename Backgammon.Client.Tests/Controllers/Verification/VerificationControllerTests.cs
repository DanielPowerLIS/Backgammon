using System;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Verification;

namespace Backgammon.Client.Tests.Controllers.Verification
{
    [TestClass]
    public sealed class VerificationControllerTests
    {
        private const string VerificationId = "verification-1";
        private const string CodeFieldName = "code";

        // CP-143.
        [TestMethod]
        public void Constructor_UnsupportedPurpose_ThrowsArgumentOutOfRangeException()
        {
            var unsupportedPurpose = (VerificationPurpose)(-1);

            Assert.Throws<ArgumentOutOfRangeException>(() => new VerificationController(unsupportedPurpose));
        }

        // CP-144.
        [TestMethod]
        public async Task ConfirmVerificationAsync_MissingCode_ReturnsInvalidCodeFormat()
        {
            var controller = new VerificationController(VerificationPurpose.SignIn);

            InputValidationResult result = await controller.ConfirmVerificationAsync(VerificationId, null);

            Assert.AreEqual((false, ErrorCodes.InvalidCodeFormat, CodeFieldName),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        // CP-145.
        [TestMethod]
        public async Task ConfirmVerificationAsync_ShortCode_ReturnsInvalidCodeFormat()
        {
            var controller = new VerificationController(VerificationPurpose.Registration);

            InputValidationResult result = await controller.ConfirmVerificationAsync(VerificationId, "AB123");

            Assert.AreEqual((false, ErrorCodes.InvalidCodeFormat, CodeFieldName),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        // CP-146.
        [TestMethod]
        public async Task ConfirmVerificationAsync_CodeWithLowercaseLetter_ReturnsInvalidCodeFormat()
        {
            var controller = new VerificationController(VerificationPurpose.SignIn);

            InputValidationResult result = await controller.ConfirmVerificationAsync(VerificationId, "aBC123");

            Assert.AreEqual((false, ErrorCodes.InvalidCodeFormat, CodeFieldName),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        // CP-147.
        [TestMethod]
        public async Task ConfirmVerificationAsync_CodeWithPunctuation_ReturnsInvalidCodeFormat()
        {
            var controller = new VerificationController(VerificationPurpose.PasswordChange);

            InputValidationResult result = await controller.ConfirmVerificationAsync(VerificationId, "AB!123");

            Assert.AreEqual((false, ErrorCodes.InvalidCodeFormat, CodeFieldName),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }
    }
}
