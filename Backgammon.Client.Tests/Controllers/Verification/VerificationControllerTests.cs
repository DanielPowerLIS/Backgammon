using System;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.Controllers.Verification;

namespace Backgammon.Client.Tests.Controllers.Verification
{
    [TestClass]
    [DoNotParallelize]
    public sealed class VerificationControllerTests
    {
        private const string VerificationId = "verification-1";
        private const string CodeFieldName = "code";

        [TestMethod]
        [DataRow("ABC1234")]
        [DataRow("ABC12６")]
        public async Task ConfirmVerificationAsync_UnsupportedCode_ReturnsLocalFormatError(string code)
        {
            var controller = new VerificationController(VerificationPurpose.PasswordChange);

            InputValidationResult result = await controller.ConfirmVerificationAsync(VerificationId, code);

            Assert.AreEqual((false, ErrorCodes.InvalidCodeFormat, CodeFieldName),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        [DataRow("confirm")]
        [DataRow("resend")]
        [DataRow("cancel")]
        public async Task PasswordChangeVerification_WithoutSession_StopsBeforeSendingRequest(string operation)
        {
            PlayerSessionContext.ClearSession();
            var controller = new VerificationController(VerificationPurpose.PasswordChange);
            Task Execute()
            {
                switch (operation)
                {
                    case "confirm":
                        return controller.ConfirmVerificationAsync(VerificationId, "ABC123");
                    case "resend":
                        return controller.ResendVerificationAsync(VerificationId);
                    case "cancel":
                        return controller.CancelVerificationAsync(VerificationId);
                    default:
                        throw new ArgumentOutOfRangeException(nameof(operation));
                }
            }

            await Assert.ThrowsAsync<NullReferenceException>(Execute);
        }

        [TestMethod]
        public void Constructor_UnsupportedPurpose_ThrowsArgumentOutOfRangeException()
        {
            var unsupportedPurpose = (VerificationPurpose)(-1);

            Assert.Throws<ArgumentOutOfRangeException>(() => new VerificationController(unsupportedPurpose));
        }

        [TestMethod]
        public async Task ConfirmVerificationAsync_MissingCode_ReturnsInvalidCodeFormat()
        {
            var controller = new VerificationController(VerificationPurpose.SignIn);

            InputValidationResult result = await controller.ConfirmVerificationAsync(VerificationId, null);

            Assert.AreEqual((false, ErrorCodes.InvalidCodeFormat, CodeFieldName),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public async Task ConfirmVerificationAsync_ShortCode_ReturnsInvalidCodeFormat()
        {
            var controller = new VerificationController(VerificationPurpose.Registration);

            InputValidationResult result = await controller.ConfirmVerificationAsync(VerificationId, "AB123");

            Assert.AreEqual((false, ErrorCodes.InvalidCodeFormat, CodeFieldName),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public async Task ConfirmVerificationAsync_CodeWithLowercaseLetter_ReturnsInvalidCodeFormat()
        {
            var controller = new VerificationController(VerificationPurpose.SignIn);

            InputValidationResult result = await controller.ConfirmVerificationAsync(VerificationId, "aBC123");

            Assert.AreEqual((false, ErrorCodes.InvalidCodeFormat, CodeFieldName),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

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
