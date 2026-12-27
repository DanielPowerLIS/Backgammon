using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public class VerificationManagerTests
    {
        [TestMethod]
        public void VerifySignIn_WrongCode_Rejects()
        {
            var manager = new VerificationManager();
            int accountId = 900001;
            Verification verification = manager.CreateVerification(accountId, "123456");

            try
            {
                string errorCode = GetFaultCode(
                    manager,
                    verification.VerificationId,
                    "000000");

                Assert.AreEqual(ErrorCodes.InvalidCode, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void VerifySignIn_Valid_ReturnsAccount()
        {
            var manager = new VerificationManager();
            int accountId = 900002;
            Verification verification = manager.CreateVerification(accountId, "123456");

            try
            {
                int verifiedAccountId = manager.VerifySignIn(
                    verification.VerificationId, "123456");

                Assert.AreEqual(accountId, verifiedAccountId);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void VerifySignIn_NullCode_Rejects()
        {
            var manager = new VerificationManager();
            int accountId = 900003;
            Verification verification = manager.CreateVerification(accountId, "123456");

            try
            {
                string errorCode = GetFaultCode(
                    manager, verification.VerificationId, null);

                Assert.AreEqual(ErrorCodes.InvalidCode, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void VerifySignIn_FifthAttempt_Exhausts()
        {
            var manager = new VerificationManager();
            int accountId = 900004;
            Verification verification = manager.CreateVerification(accountId, "123456");

            try
            {
                for (int attempt = 1; attempt < 5; attempt++)
                {
                    GetFaultCode(manager, verification.VerificationId, "000000");
                }

                string errorCode = GetFaultCode(
                    manager, verification.VerificationId, "000000");

                Assert.AreEqual(ErrorCodes.AttemptsExhausted, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void CreateVerification_Again_InvalidatesPrevious()
        {
            var manager = new VerificationManager();
            int accountId = 900005;
            Verification first = manager.CreateVerification(accountId, "123456");
            Verification second = manager.CreateVerification(accountId, "654321");

            try
            {
                string errorCode = GetFaultCode(
                    manager, first.VerificationId, "123456");

                Assert.AreEqual(ErrorCodes.RequestNotFound, errorCode);
            }
            finally
            {
                manager.DiscardVerification(first.VerificationId);
                manager.DiscardVerification(second.VerificationId);
            }
        }

        [TestMethod]
        public void CancelVerification_Valid_InvalidatesCode()
        {
            var manager = new VerificationManager();
            int accountId = 900006;
            Verification verification = manager.CreateVerification(accountId, "123456");

            try
            {
                manager.CancelVerification(verification.VerificationId);

                string errorCode = GetFaultCode(
                    manager, verification.VerificationId, "123456");

                Assert.AreEqual(ErrorCodes.RequestNotFound, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void VerifySignIn_Reused_Rejects()
        {
            var manager = new VerificationManager();
            int accountId = 900007;
            Verification verification = manager.CreateVerification(accountId, "123456");

            try
            {
                manager.VerifySignIn(verification.VerificationId, "123456");

                string errorCode = GetFaultCode(
                    manager, verification.VerificationId, "123456");

                Assert.AreEqual(ErrorCodes.RequestNotFound, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void GetVerificationForResend_Valid_ReturnsRequest()
        {
            var manager = new VerificationManager();
            int accountId = 900008;
            Verification verification = manager.CreateVerification(accountId, "123456");

            try
            {
                Verification request = manager.GetVerificationForResend(
                    verification.VerificationId);

                Assert.AreEqual(verification.VerificationId, request.VerificationId);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void PrepareReplacement_TooSoon_Rejects()
        {
            var manager = new VerificationManager();
            int accountId = 900009;
            Verification verification = manager.CreateVerification(accountId, "123456");

            try
            {
                string errorCode = GetReplacementFaultCode(
                    manager, verification.VerificationId, "654321");

                Assert.AreEqual(ErrorCodes.ResendTooSoon, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void CreateVerification_OtherAccount_PreservesCode()
        {
            var manager = new VerificationManager();
            Verification first = manager.CreateVerification(900010, "123456");
            Verification second = manager.CreateVerification(900011, "654321");

            try
            {
                int verifiedAccountId = manager.VerifySignIn(
                    first.VerificationId, "123456");

                Assert.AreEqual(900010, verifiedAccountId);
            }
            finally
            {
                manager.DiscardVerification(first.VerificationId);
                manager.DiscardVerification(second.VerificationId);
            }
        }

        [TestMethod]
        public void VerifyRegistration_Valid_ReturnsUsername()
        {
            var manager = new VerificationManager();
            RegistrationContext context = CreateRegistrationContext("registro01@example.test");
            Verification verification = manager.CreateRegistrationVerification(context, "123456");

            try
            {
                RegistrationContext verified = manager.VerifyRegistration(
                    verification.VerificationId, "123456");

                Assert.AreEqual(context.Username, verified.Username);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void VerifyRegistration_WrongCode_Rejects()
        {
            var manager = new VerificationManager();
            RegistrationContext context = CreateRegistrationContext("registro02@example.test");
            Verification verification = manager.CreateRegistrationVerification(context, "123456");

            try
            {
                string errorCode = GetRegistrationFaultCode(
                    manager, verification.VerificationId, "000000");

                Assert.AreEqual(ErrorCodes.InvalidCode, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void CancelRegistration_Valid_InvalidatesCode()
        {
            var manager = new VerificationManager();
            RegistrationContext context = CreateRegistrationContext("registro03@example.test");
            Verification verification = manager.CreateRegistrationVerification(context, "123456");

            try
            {
                manager.CancelRegistrationVerification(verification.VerificationId);

                string errorCode = GetRegistrationFaultCode(
                    manager, verification.VerificationId, "123456");

                Assert.AreEqual(ErrorCodes.RequestNotFound, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void CreateRegistration_TooSoon_Rejects()
        {
            var manager = new VerificationManager();
            RegistrationContext context = CreateRegistrationContext("registro04@example.test");
            Verification verification = manager.CreateRegistrationVerification(context, "123456");

            try
            {
                string errorCode = GetRegistrationCreateFaultCode(
                    manager, context, "654321");

                Assert.AreEqual(ErrorCodes.ResendTooSoon, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void CreateRegistration_EmailCase_EnforcesWait()
        {
            var manager = new VerificationManager();
            RegistrationContext firstContext = CreateRegistrationContext(
                "registro05@example.test");
            RegistrationContext secondContext = CreateRegistrationContext(
                "REGISTRO05@example.test");
            Verification verification = manager.CreateRegistrationVerification(
                firstContext, "123456");

            try
            {
                string errorCode = GetRegistrationCreateFaultCode(
                    manager, secondContext, "654321");

                Assert.AreEqual(ErrorCodes.ResendTooSoon, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void CreatePasswordChange_Valid_KeepsSession()
        {
            var manager = new VerificationManager();
            Verification context = CreatePasswordChangeContext(900020, "session-20");
            Verification verification = manager.CreatePasswordChangeVerification(
                context, "123456");

            try
            {
                Assert.AreEqual(context.SessionId, verification.SessionId);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void VerifyPasswordChange_Valid_ReturnsAccount()
        {
            var manager = new VerificationManager();
            Verification context = CreatePasswordChangeContext(900021, "session-21");
            Verification verification = manager.CreatePasswordChangeVerification(
                context, "123456");

            try
            {
                Verification verified = manager.VerifyPasswordChange(
                    verification.VerificationId, "123456", context.SessionId);

                Assert.AreEqual(context.AccountId, verified.AccountId);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void VerifyPasswordChange_OtherSession_Rejects()
        {
            var manager = new VerificationManager();
            Verification context = CreatePasswordChangeContext(900022, "session-22");
            Verification verification = manager.CreatePasswordChangeVerification(
                context, "123456");

            try
            {
                string errorCode = GetPasswordChangeFaultCode(
                    manager, verification.VerificationId, "123456", "other-session");

                Assert.AreEqual(ErrorCodes.AccessDenied, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void VerifyPasswordChange_WrongCode_Rejects()
        {
            var manager = new VerificationManager();
            Verification context = CreatePasswordChangeContext(900023, "session-23");
            Verification verification = manager.CreatePasswordChangeVerification(
                context, "123456");

            try
            {
                string errorCode = GetPasswordChangeFaultCode(
                    manager, verification.VerificationId, "000000", context.SessionId);

                Assert.AreEqual(ErrorCodes.InvalidCode, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        [TestMethod]
        public void CancelPasswordChange_Valid_InvalidatesCode()
        {
            var manager = new VerificationManager();
            Verification context = CreatePasswordChangeContext(900024, "session-24");
            Verification verification = manager.CreatePasswordChangeVerification(
                context, "123456");

            try
            {
                manager.CancelPasswordChangeVerification(
                    verification.VerificationId, context.SessionId);

                string errorCode = GetPasswordChangeFaultCode(
                    manager, verification.VerificationId, "123456", context.SessionId);

                Assert.AreEqual(ErrorCodes.RequestNotFound, errorCode);
            }
            finally
            {
                manager.DiscardVerification(verification.VerificationId);
            }
        }

        private static RegistrationContext CreateRegistrationContext(string email)
        {
            var context = new RegistrationContext
            {
                Email = email,
                Username = "TestUser",
                Name = "Test",
                PaternalSurname = "Player",
                MaternalSurname = "Example",
                PasswordHash = "test-hash"
            };

            return context;
        }

        private static Verification CreatePasswordChangeContext(
            int accountId, string sessionId)
        {
            var context = new Verification
            {
                AccountId = accountId,
                SessionId = sessionId,
                ExpectedPasswordHash = "previous-hash",
                NewPasswordHash = "new-hash"
            };

            return context;
        }

        private static string GetRegistrationFaultCode(
            VerificationManager manager, string verificationId, string code)
        {
            string errorCode = string.Empty;

            try
            {
                manager.VerifyRegistration(verificationId, code);
            }
            catch (FaultException<VerificationFault> exception)
            {
                errorCode = exception.Detail.ErrorCode;
            }

            return errorCode;
        }

        private static string GetRegistrationCreateFaultCode(
            VerificationManager manager, RegistrationContext context, string code)
        {
            string errorCode = string.Empty;

            try
            {
                manager.CreateRegistrationVerification(context, code);
            }
            catch (FaultException<VerificationFault> exception)
            {
                errorCode = exception.Detail.ErrorCode;
            }

            return errorCode;
        }

        private static string GetPasswordChangeFaultCode(
            VerificationManager manager,
            string verificationId,
            string code,
            string sessionId)
        {
            string errorCode = string.Empty;

            try
            {
                manager.VerifyPasswordChange(verificationId, code, sessionId);
            }
            catch (FaultException<VerificationFault> exception)
            {
                errorCode = exception.Detail.ErrorCode;
            }

            return errorCode;
        }

        private static string GetFaultCode(VerificationManager manager, string verificationId, string code)
        {
            string errorCode = string.Empty;

            try
            {
                manager.VerifySignIn(verificationId, code);
            }
            catch (FaultException<VerificationFault> exception)
            {
                errorCode = exception.Detail.ErrorCode;
            }

            return errorCode;
        }

        private static string GetReplacementFaultCode(VerificationManager manager,string verificationId,string newCode)
        {
            string errorCode = string.Empty;

            try
            {
                manager.PrepareReplacement(verificationId, newCode);
            }
            catch (FaultException<VerificationFault> exception)
            {
                errorCode = exception.Detail.ErrorCode;
            }

            return errorCode;
        }
    }
}
