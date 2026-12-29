using System;
using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.Validation;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Services;

using StoredAccount = Backgammon.Server.Persistence.Data.Account;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class AuthenticationServiceTests
    {
        private const int AccountId = 51;
        private const int ProfileId = 920051;
        private const string Email = "rosa@example.com";
        private const string CurrentPassword = "current-password!";
        private const string NewPassword = "changed-password!";
        private const string Username = "Rosa";
        private const string SampleCode = "RQ82V7";
        private static readonly PasswordHashService Passwords = new PasswordHashService();
        private static readonly string StoredPassword = Passwords.HashPassword(CurrentPassword);

        private readonly AccountRepositoryStub _repository = new AccountRepositoryStub();
        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private readonly VerificationManager _verifications = new VerificationManager();
        private readonly List<string> _sessionIds = new List<string>();
        private readonly List<string> _verificationIds = new List<string>();
        private AuthenticationService _service;
        private string _recipient;
        private string _deliveredCode;

        public enum MatchOutcome
        {
            UnknownAccount,
            WrongPassword,
            MissingProfile,
            AmbiguousAccount
        }

        [TestInitialize]
        public void CreateService()
        {
            _service = new AuthenticationService(_repository, DeliverCode);
        }

        [TestCleanup]
        public void ClearRequestsAndSessions()
        {
            foreach (string verificationId in _verificationIds)
            {
                _verifications.DiscardVerification(verificationId);
            }
            foreach (string sessionId in _sessionIds)
            {
                _sessions.RemoveSession(sessionId);
            }
        }

        [TestMethod]
        [DataRow(true, null, null)]
        [DataRow(false, " ", CurrentPassword)]
        [DataRow(false, Username, " ")]
        public void SignIn_WithoutRequiredCredentials_ReturnsInvalidInput(bool missing, string identifier, string password)
        {
            Credentials credentials = missing ? null : new Credentials { Identifier = identifier, Password = password };

            string code = ReadAuthenticationFault(() => _service.SignIn(credentials));

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        [TestMethod]
        [DataRow(MatchOutcome.UnknownAccount)]
        [DataRow(MatchOutcome.WrongPassword)]
        [DataRow(MatchOutcome.MissingProfile)]
        [DataRow(MatchOutcome.AmbiguousAccount)]
        public void SignIn_WithoutExactlyOneMatchingProfile_RejectsBeforeSendingCode(MatchOutcome outcome)
        {
            List<StoredAccount> accounts = CredentialsResult(outcome);
            _repository.FindAccounts = id => accounts;
            string password = outcome == MatchOutcome.WrongPassword ? "different-password!" : CurrentPassword;
            var credentials = new Credentials { Identifier = Username, Password = password };

            string code = ReadAuthenticationFault(() => _service.SignIn(credentials));

            Assert.AreEqual((ErrorCodes.InvalidCredentials, (string)null), (code, _deliveredCode));
        }

        [TestMethod]
        public void SignIn_AndConfirm_UsesTrimmedIdentifierAndCreatesSessionForVerifiedProfile()
        {
            string searchedIdentifier = null;
            List<StoredAccount> Find(string identifier)
            {
                searchedIdentifier = identifier;
                return new List<StoredAccount> { ValidAccount() };
            }
            _repository.FindAccounts = Find;
            _repository.FindById = id => ValidAccount();
            var credentials = new Credentials { Identifier = "  Rosa  ", Password = CurrentPassword };

            Verification request = Track(_service.SignIn(credentials));
            PlayerSession session = _service.ConfirmVerification(request.VerificationId, _deliveredCode);
            _sessionIds.Add(session.SessionId);

            Assert.AreEqual((Username, Email, AccountId, ProfileId, Username, false),
                (searchedIdentifier, _recipient, request.AccountId, session.PlayerId, session.Username, session.IsGuest));
        }

        [TestMethod]
        public void SignIn_WhenAccountLookupFails_ReturnsServiceUnavailable()
        {
            _repository.FindAccounts = id => throw new EntityException("Account storage is unavailable.");
            var credentials = new Credentials { Identifier = Username, Password = CurrentPassword };

            string code = ReadAuthenticationFault(() => _service.SignIn(credentials));

            Assert.AreEqual(ErrorCodes.ServiceUnavailable, code);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ConfirmVerification_WhenProfileOrAccountDisappears_ReturnsInvalidCredentials(bool accountRemoved)
        {
            _repository.FindById = accountRemoved ? (Func<int, StoredAccount>)AccountNotFound : AccountWithoutProfile;
            Verification request = Track(_verifications.CreateVerification(AccountId, SampleCode));

            string code = ReadAuthenticationFault(() => _service.ConfirmVerification(request.VerificationId, SampleCode));

            Assert.AreEqual(ErrorCodes.InvalidCredentials, code);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void ConfirmVerification_WhenStorageFails_ReturnsServiceUnavailable()
        {
            _repository.FindById = id => throw new EntityException("Account storage unavailable.");
            Verification request = Track(_verifications.CreateVerification(AccountId, SampleCode));

            string code = ReadAuthenticationFault(() => _service.ConfirmVerification(request.VerificationId, SampleCode));

            Assert.AreEqual(ErrorCodes.ServiceUnavailable, code);
        }

        [TestMethod]
        [DataRow(false, ErrorCodes.InvalidCode)]
        [DataRow(true, ErrorCodes.RequestNotFound)]
        public void ConfirmVerification_WithIncorrectCodeOrCanceledRequest_RejectsSignIn(bool canceled, string expected)
        {
            Verification request = Track(_verifications.CreateVerification(AccountId, SampleCode));
            if (canceled)
            {
                _service.CancelVerification(request.VerificationId);
            }
            string submittedCode = canceled ? SampleCode : "XX2345";

            string code = ServiceFaultCode.Read<VerificationFault>(
                () => _service.ConfirmVerification(request.VerificationId, submittedCode), fault => fault.ErrorCode);

            Assert.AreEqual(expected, code);
        }

        [TestMethod]
        [DataRow("", NewPassword)]
        [DataRow(CurrentPassword, " ")]
        [DataRow(CurrentPassword, "abc!123")]
        [DataRow(CurrentPassword, "password900")]
        [DataRow(CurrentPassword, CurrentPassword)]
        public void RequestPasswordChange_WhenInputIsInvalid_ReturnsInvalidInput(string current, string replacement)
        {
            string code = ReadAuthenticationFault(() => _service.RequestPasswordChange(null, current, replacement));

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        [TestMethod]
        [DataRow(false, ErrorCodes.SessionExpired)]
        [DataRow(true, ErrorCodes.AccessDenied)]
        public void RequestPasswordChange_WithExpiredOrGuestSession_RejectsRequest(bool guest, string expected)
        {
            string sessionId = guest ? OpenSession(guest: true).SessionId : Guid.NewGuid().ToString();

            string code = ReadAuthenticationFault(
                () => _service.RequestPasswordChange(sessionId, CurrentPassword, NewPassword));

            Assert.AreEqual(expected, code);
        }

        [TestMethod]
        [DataRow(0, ErrorCodes.InvalidCredentials)]
        [DataRow(1, ErrorCodes.InvalidCredentials)]
        [DataRow(2, ErrorCodes.ServiceUnavailable)]
        public void RequestPasswordChange_WhenAccountCannotBeVerified_DoesNotSendCode(int failure, string expected)
        {
            PlayerSession session = OpenSession();
            _repository.FindByProfileId = failure == 1 ? (Func<int, StoredAccount>)AccountNotFound : ReadProfileForPassword;
            StoredAccount ReadProfileForPassword(int profileId)
            {
                if (failure == 2)
                {
                    throw new EntityException("Account storage is unavailable.");
                }
                return ValidAccount();
            }

            string code = ReadAuthenticationFault(
                () => _service.RequestPasswordChange(session.SessionId, "wrong-password!", NewPassword));

            Assert.AreEqual((expected, (string)null), (code, _deliveredCode));
        }

        [TestMethod]
        public void ConfirmPasswordChange_PersistsReplacementOnlyAfterCorrectVerification()
        {
            PlayerSession session = OpenSession();
            (int Id, string Expected, string Replacement) updated = default;
            bool Update(int accountId, string expected, string replacement)
            {
                updated = (accountId, expected, replacement);
                return true;
            }
            _repository.FindByProfileId = id => ValidAccount();
            _repository.UpdatePassword = Update;

            Verification request = Track(_service.RequestPasswordChange(session.SessionId, CurrentPassword, NewPassword));
            int updatedBeforeVerification = updated.Id;
            _service.ConfirmPasswordChange(session.SessionId, request.VerificationId, _deliveredCode);

            Assert.AreEqual((0, AccountId, StoredPassword, true, Email),
                (updatedBeforeVerification, updated.Id, updated.Expected,
                    Passwords.VerifyPassword(NewPassword, updated.Replacement), _recipient));
        }

        [TestMethod]
        public void ConfirmPasswordChange_WhenStoredPasswordChangedInMeantime_ReturnsInvalidRequest()
        {
            PlayerSession session = OpenSession();
            _repository.FindByProfileId = id => ValidAccount();
            _repository.UpdatePassword = (id, expected, replacement) => false;
            Verification request = Track(_service.RequestPasswordChange(session.SessionId, CurrentPassword, NewPassword));

            string code = ReadAuthenticationFault(
                () => _service.ConfirmPasswordChange(session.SessionId, request.VerificationId, _deliveredCode));

            Assert.AreEqual(ErrorCodes.InvalidRequest, code);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(PasswordWriteFailure.Database, ErrorCodes.ServiceUnavailable)]
        [DataRow(PasswordWriteFailure.Update, ErrorCodes.ServiceUnavailable)]
        [DataRow(PasswordWriteFailure.EntityValidation, ErrorCodes.ServiceUnavailable)]
        [DataRow(PasswordWriteFailure.AccountRemoved, ErrorCodes.InvalidRequest)]
        public void ConfirmPasswordChange_StorageRejectsChange_ReturnsCorrespondingFault(
            PasswordWriteFailure reason, string expectedCode)
        {
            PlayerSession session = OpenSession();
            var context = new Verification
            {
                AccountId = AccountId,
                SessionId = session.SessionId,
                ExpectedPasswordHash = "stored-fixture",
                NewPasswordHash = "replacement-fixture"
            };
            Verification request = Track(_verifications.CreatePasswordChangeVerification(context, SampleCode));
            Exception error = CreateWriteFailure(reason);
            _repository.UpdatePassword = (id, expected, replacement) => throw error;

            string code = ReadAuthenticationFault(
                () => _service.ConfirmPasswordChange(session.SessionId, request.VerificationId, SampleCode));

            Assert.AreEqual(expectedCode, code);
        }

        public enum PasswordWriteFailure
        {
            Database,
            Update,
            EntityValidation,
            AccountRemoved
        }

        private static Exception CreateWriteFailure(PasswordWriteFailure reason)
        {
            switch (reason)
            {
                case PasswordWriteFailure.Database:
                    return new EntityException("Account storage unavailable.");
                case PasswordWriteFailure.Update:
                    return new DbUpdateException("Password update failed.");
                case PasswordWriteFailure.EntityValidation:
                    return new DbEntityValidationException("Password record was invalid.");
                case PasswordWriteFailure.AccountRemoved:
                    return new KeyNotFoundException("Account no longer exists.");
                default:
                    throw new ArgumentOutOfRangeException(nameof(reason));
            }
        }

        [TestMethod]
        public void CancelPasswordChange_RemovesPendingRequest()
        {
            PlayerSession session = OpenSession();
            _repository.FindByProfileId = id => ValidAccount();
            Verification request = Track(_service.RequestPasswordChange(session.SessionId, CurrentPassword, NewPassword));
            _service.CancelPasswordChangeVerification(session.SessionId, request.VerificationId);

            string code = ServiceFaultCode.Read<VerificationFault>(
                () => _service.ConfirmPasswordChange(session.SessionId, request.VerificationId, _deliveredCode),
                fault => fault.ErrorCode);

            Assert.AreEqual(ErrorCodes.RequestNotFound, code);
        }

        [TestMethod]
        public void ConfirmPasswordChange_DifferentSession_ReturnsAccessDenied()
        {
            PlayerSession owner = OpenSession();
            PlayerSession differentPlayer = OpenSession(profileId: ProfileId + 1);
            _repository.FindByProfileId = id => ValidAccount();
            Verification request = Track(_service.RequestPasswordChange(owner.SessionId, CurrentPassword, NewPassword));

            string code = ServiceFaultCode.Read<VerificationFault>(
                () => _service.ConfirmPasswordChange(differentPlayer.SessionId, request.VerificationId, _deliveredCode),
                fault => fault.ErrorCode);

            Assert.AreEqual(ErrorCodes.AccessDenied, code);
        }

        [TestMethod]
        public void ResendVerification_ImmediatelyAfterIssuingCode_ReportsCooldown()
        {
            _repository.FindAccounts = id => new List<StoredAccount> { ValidAccount() };
            _repository.FindById = ValidAccount;
            var credentials = new Credentials { Identifier = Username, Password = CurrentPassword };
            Verification request = Track(_service.SignIn(credentials));

            string code = ServiceFaultCode.Read<VerificationFault>(
                () => _service.ResendVerification(request.VerificationId), fault => fault.ErrorCode);

            Assert.AreEqual(ErrorCodes.ResendTooSoon, code);
        }

        private void DeliverCode(string recipient, string code)
        {
            _recipient = recipient;
            _deliveredCode = code;
        }

        private Verification Track(Verification request)
        {
            _verificationIds.Add(request.VerificationId);
            return request;
        }

        private PlayerSession OpenSession(bool guest = false, int profileId = ProfileId)
        {
            PlayerSession session = guest ? _sessions.CreateGuestSession() : _sessions.CreateSession(profileId, Username);
            _sessionIds.Add(session.SessionId);
            return session;
        }

        private static string ReadAuthenticationFault(Action action)
        {
            return ServiceFaultCode.Read<AuthenticationFault>(action, fault => fault.ErrorCode);
        }

        private static List<StoredAccount> CredentialsResult(MatchOutcome outcome)
        {
            switch (outcome)
            {
                case MatchOutcome.UnknownAccount:
                    return new List<StoredAccount>();
                case MatchOutcome.WrongPassword:
                    return new List<StoredAccount> { ValidAccount() };
                case MatchOutcome.MissingProfile:
                    return new List<StoredAccount> { AccountWithoutProfile(AccountId) };
                case MatchOutcome.AmbiguousAccount:
                    return new List<StoredAccount> { ValidAccount(), ValidAccount(AccountId + 1) };
                default:
                    throw new ArgumentOutOfRangeException(nameof(outcome));
            }
        }

        private static StoredAccount ValidAccount(int id = AccountId)
        {
            var account = AccountWithoutProfile(id);
            account.Profile = new Profile { IdProfilePK = ProfileId, Username = Username };
            return account;
        }

        private static StoredAccount AccountWithoutProfile(int id)
        {
            return new StoredAccount { IdAccountPK = id, Email = Email, Password = StoredPassword };
        }

        private static StoredAccount AccountNotFound(int id)
        {
            throw new KeyNotFoundException("The account no longer exists.");
        }
    }
}
