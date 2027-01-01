using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.PasswordChange;
using Backgammon.Client.Controllers.Session;

using VerificationData = Backgammon.Client.AuthenticationReference.Verification;

namespace Backgammon.Client.Tests.Controllers.PasswordChange
{
    [TestClass]
    [DoNotParallelize]
    public sealed class PasswordChangeControllerTests
    {
        private const string CurrentPassword = "OldPass!";
        private const string ValidNewPassword = "NewPass!";

        [TestCleanup]
        public void ClearSession()
        {
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        public async Task RequestPasswordChangeAsync_ValidInput_SendsSessionAndStoresVerificationId()
        {
            const string sessionId = "session-password";
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = sessionId });
            (string Session, string Current, string Replacement) sent = default;
            Task<VerificationData> Request(string session, string current, string replacement)
            {
                sent = (session, current, replacement);
                return Task.FromResult(new VerificationData { VerificationId = "change-1" });
            }
            var controller = new PasswordChangeController(Request);

            InputValidationResult result = await controller.RequestPasswordChangeAsync(
                CurrentPassword, ValidNewPassword, ValidNewPassword);

            Assert.AreEqual((true, (sessionId, CurrentPassword, ValidNewPassword), "change-1"),
                (result.IsValid, sent, controller.VerificationId));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task RequestPasswordChangeAsync_WhenRetryFails_ClearsPreviousVerificationId(bool timeout)
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = "session-password" });
            Exception expected = timeout ? (Exception)new TimeoutException() :
                new FaultException<AuthenticationFault>(new AuthenticationFault { ErrorCode = ErrorCodes.InvalidCredentials });
            int calls = 0;
            Task<VerificationData> Request(string session, string current, string replacement)
            {
                calls++;
                return calls == 1 ? Task.FromResult(new VerificationData { VerificationId = "change-1" }) :
                    Task.FromException<VerificationData>(expected);
            }
            var controller = new PasswordChangeController(Request);
            await controller.RequestPasswordChangeAsync(CurrentPassword, ValidNewPassword, ValidNewPassword);

            Exception actual = null;
            try
            {
                await controller.RequestPasswordChangeAsync(CurrentPassword, ValidNewPassword, ValidNewPassword);
            }
            catch (Exception error) when (error is TimeoutException || error is FaultException<AuthenticationFault>)
            {
                actual = error;
            }

            Assert.AreEqual((expected, string.Empty), (actual, controller.VerificationId));
        }

        [TestMethod]
        public async Task RequestPasswordChangeAsync_NoSession_StopsBeforeSendingPasswordChange()
        {
            PlayerSessionContext.ClearSession();
            var controller = new PasswordChangeController((session, current, replacement) => throw new InvalidOperationException());

            await Assert.ThrowsAsync<NullReferenceException>(
                () => controller.RequestPasswordChangeAsync(CurrentPassword, ValidNewPassword, ValidNewPassword));
        }

        [TestMethod]
        public async Task RequestPasswordChangeAsync_PasswordWithoutSymbol_ReturnsLocalErrorBeforeSessionLookup()
        {
            const string withoutSymbol = "PlayerNext9";
            PlayerSessionContext.ClearSession();
            var controller = new PasswordChangeController((session, current, replacement) => throw new InvalidOperationException());

            InputValidationResult result = await controller.RequestPasswordChangeAsync(
                CurrentPassword, withoutSymbol, withoutSymbol);

            Assert.AreEqual((false, ErrorCodes.InvalidPassword, "newPassword"), (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public void ValidatePasswords_BlankConfirmation_IdentifiesMissingField()
        {
            var controller = new PasswordChangeController();

            InputValidationResult result = controller.ValidatePasswords(CurrentPassword, ValidNewPassword, " ");

            Assert.AreEqual((false, ErrorCodes.RequiredFields, "passwordConfirmation"),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public void ValidatePasswords_NewPasswordBelowMinimumLength_IdentifiesInvalidPassword()
        {
            var controller = new PasswordChangeController();
            const string shortPassword = "123456!";

            InputValidationResult result = controller.ValidatePasswords(CurrentPassword, shortPassword, shortPassword);

            Assert.AreEqual((false, ErrorCodes.InvalidPassword, "newPassword"),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public void ValidatePasswords_ConfirmationDiffersInCase_ReturnsPasswordMismatch()
        {
            var controller = new PasswordChangeController();

            InputValidationResult result = controller.ValidatePasswords(CurrentPassword, ValidNewPassword, "newPass!");

            Assert.AreEqual((false, ErrorCodes.PasswordMismatch, "passwordConfirmation"),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public void ValidatePasswords_NewPasswordEqualsCurrent_ReturnsPasswordUnchanged()
        {
            var controller = new PasswordChangeController();

            InputValidationResult result =
                controller.ValidatePasswords(CurrentPassword, CurrentPassword, CurrentPassword);

            Assert.AreEqual((false, ErrorCodes.PasswordUnchanged, "newPassword"),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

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
