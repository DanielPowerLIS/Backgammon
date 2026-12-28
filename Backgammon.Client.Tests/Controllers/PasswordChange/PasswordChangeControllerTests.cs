using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.PasswordChange;

namespace Backgammon.Client.Tests.Controllers.PasswordChange
{
    [TestClass]
    public sealed class PasswordChangeControllerTests
    {
        private const string CurrentPassword = "OldPass!";
        private const string ValidNewPassword = "NewPass!";

        // CP-046.
        [TestMethod]
        public void ValidatePasswords_BlankConfirmation_IdentifiesMissingField()
        {
            var controller = new PasswordChangeController();

            InputValidationResult result = controller.ValidatePasswords(CurrentPassword, ValidNewPassword, " ");

            Assert.AreEqual((false, ErrorCodes.RequiredFields, "passwordConfirmation"),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        // CP-047.
        [TestMethod]
        public void ValidatePasswords_NewPasswordBelowMinimumLength_IdentifiesInvalidPassword()
        {
            var controller = new PasswordChangeController();
            const string shortPassword = "123456!";

            InputValidationResult result = controller.ValidatePasswords(CurrentPassword, shortPassword, shortPassword);

            Assert.AreEqual((false, ErrorCodes.InvalidPassword, "newPassword"),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        // CP-048.
        [TestMethod]
        public void ValidatePasswords_ConfirmationDiffersInCase_ReturnsPasswordMismatch()
        {
            var controller = new PasswordChangeController();

            InputValidationResult result = controller.ValidatePasswords(CurrentPassword, ValidNewPassword, "newPass!");

            Assert.AreEqual((false, ErrorCodes.PasswordMismatch, "passwordConfirmation"),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        // CP-049.
        [TestMethod]
        public void ValidatePasswords_NewPasswordEqualsCurrent_ReturnsPasswordUnchanged()
        {
            var controller = new PasswordChangeController();

            InputValidationResult result =
                controller.ValidatePasswords(CurrentPassword, CurrentPassword, CurrentPassword);

            Assert.AreEqual((false, ErrorCodes.PasswordUnchanged, "newPassword"),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        // CP-050.
        [TestMethod]
        public void ValidatePasswords_ConfirmedNewPasswordAtMinimumLength_ReturnsValid()
        {
            var controller = new PasswordChangeController();

            InputValidationResult result =
                controller.ValidatePasswords(CurrentPassword, ValidNewPassword, ValidNewPassword);

            Assert.IsTrue(result.IsValid);
        }
    }
}
