using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

using StoredAccount = Backgammon.Server.Persistence.Data.Account;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class VerificationResendFlowTests
    {
        private const string Code = "ABC123";
        private const string Email = "verification@example.test";
        private static int _lastAccountId = 980000;
        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private readonly List<string> _requests = new List<string>();
        private VerificationManager _manager;
        private AuthenticationService _authentication;
        private RegistrationService _registration;
        private DateTime _now = new DateTime(2026, 1, 20, 13, 0, 0, DateTimeKind.Utc);
        private PlayerSession _session;
        private Exception _deliveryError;
        private string _deliveredCode;
        private string _deliveredEmail;
        private int _deliveries;
        private int _accountId;

        [TestInitialize]
        public void CreateVerificationServices()
        {
            _accountId = Interlocked.Increment(ref _lastAccountId);
            _session = _sessions.CreateSession(_accountId, "Player");
            _manager = new VerificationManager(() => _now);
            var accounts = new AccountRepositoryStub { FindById = id => new StoredAccount { IdAccountPK = id, Email = Email } };
            _authentication = new AuthenticationService(accounts, Deliver, _manager);
            _registration = new RegistrationService(accounts, Deliver, _manager);
        }

        [TestCleanup]
        public void ClearRequests()
        {
            foreach (string id in _requests)
            {
                _manager.DiscardVerification(id);
            }
            _sessions.RemoveSession(_session?.SessionId);
        }

        [TestMethod]
        [DataRow(VerificationPurpose.SignIn)]
        [DataRow(VerificationPurpose.PasswordChange)]
        [DataRow(VerificationPurpose.Registration)]
        public void Resend_BeforeCooldownEnds_RejectsWithoutSendingAndKeepsOriginal(VerificationPurpose purpose)
        {
            string original = Issue(purpose);
            _now = _now.AddSeconds(29);

            string fault = VerificationError(() => Resend(purpose, original));

            Assert.AreEqual((ErrorCodes.ResendTooSoon, 0, original),
                (fault, _deliveries, ReadActive(purpose, original).VerificationId));
        }

        [TestMethod]
        [DataRow(VerificationPurpose.SignIn)]
        [DataRow(VerificationPurpose.PasswordChange)]
        [DataRow(VerificationPurpose.Registration)]
        public void Resend_AtCooldownBoundary_ActivatesDeliveredCodeAndRetiresPreviousRequest(VerificationPurpose purpose)
        {
            string original = Issue(purpose);
            _now = _now.AddSeconds(30);

            Verification replacement = Resend(purpose, original);
            string previousFault = VerificationError(() => ReadActive(purpose, original));
            Verification active = ReadActive(purpose, replacement.VerificationId);

            Assert.AreEqual((ErrorCodes.RequestNotFound, 1, purpose, 6, replacement.VerificationId),
                (previousFault, _deliveries, active.Purpose, _deliveredCode.Length, active.VerificationId));
        }

        [TestMethod]
        [DataRow(VerificationPurpose.SignIn)]
        [DataRow(VerificationPurpose.PasswordChange)]
        [DataRow(VerificationPurpose.Registration)]
        public void Resend_AtExpirationBoundary_RejectsAndRemovesExpiredRequest(VerificationPurpose purpose)
        {
            string original = Issue(purpose);
            _now = _now.AddMinutes(5);

            string first = VerificationError(() => Resend(purpose, original));
            string second = VerificationError(() => ReadActive(purpose, original));

            Assert.AreEqual((ErrorCodes.RequestExpired, ErrorCodes.RequestNotFound, 0), (first, second, _deliveries));
        }

        [TestMethod]
        [DataRow(VerificationPurpose.SignIn)]
        [DataRow(VerificationPurpose.PasswordChange)]
        [DataRow(VerificationPurpose.Registration)]
        public void Resend_DeliveryFails_LeavesPriorRequestActive(VerificationPurpose purpose)
        {
            string original = Issue(purpose);
            _now = _now.AddSeconds(31);
            var failure = new CommunicationException("Email delivery unavailable.");
            _deliveryError = failure;
            CommunicationException actual = null;

            try
            {
                Resend(purpose, original);
            }
            catch (CommunicationException error)
            {
                actual = error;
            }

            Assert.AreEqual((failure, original, 1), (actual, ReadActive(purpose, original).VerificationId, _deliveries));
        }

        [TestMethod]
        [DataRow(VerificationPurpose.SignIn)]
        [DataRow(VerificationPurpose.PasswordChange)]
        [DataRow(VerificationPurpose.Registration)]
        public void Resend_DeliveryRecovers_RetryActivatesOnlyNewlyDeliveredRequest(VerificationPurpose purpose)
        {
            string original = Issue(purpose);
            _now = _now.AddSeconds(31);
            _deliveryError = new CommunicationException();
            TryFailedDelivery(purpose, original);
            _deliveryError = null;

            Verification replacement = Resend(purpose, original);

            Assert.AreEqual((2, replacement.VerificationId, ErrorCodes.RequestNotFound, Recipient(purpose)),
                (_deliveries, ReadActive(purpose, replacement.VerificationId).VerificationId,
                    VerificationError(() => ReadActive(purpose, original)), _deliveredEmail));
        }

        [TestMethod]
        [DataRow(VerificationPurpose.SignIn)]
        [DataRow(VerificationPurpose.PasswordChange)]
        [DataRow(VerificationPurpose.Registration)]
        public void Cancel_AfterSuccessfulReplacement_RemovesActiveReplacement(VerificationPurpose purpose)
        {
            string original = Issue(purpose);
            _now = _now.AddSeconds(31);
            Verification replacement = Resend(purpose, original);

            Cancel(purpose, replacement.VerificationId);

            Assert.AreEqual((ErrorCodes.RequestNotFound, ErrorCodes.RequestNotFound),
                (VerificationError(() => ReadActive(purpose, original)),
                    VerificationError(() => ReadActive(purpose, replacement.VerificationId))));
        }

        [TestMethod]
        [DataRow(VerificationPurpose.SignIn)]
        [DataRow(VerificationPurpose.PasswordChange)]
        [DataRow(VerificationPurpose.Registration)]
        public void Resend_WhileReplacementIsPending_RejectsUntilPendingDeliveryIsDiscarded(VerificationPurpose purpose)
        {
            string original = Issue(purpose);
            _now = _now.AddSeconds(31);
            string pending = Keep(_manager.PrepareReplacement(original, Code)).VerificationId;

            string blocked = VerificationError(() => Resend(purpose, original));
            _manager.DiscardVerification(pending);
            Verification replacement = Resend(purpose, original);

            Assert.AreEqual((ErrorCodes.ResendTooSoon, 1, replacement.VerificationId),
                (blocked, _deliveries, ReadActive(purpose, replacement.VerificationId).VerificationId));
        }

        private string Issue(VerificationPurpose purpose)
        {
            switch (purpose)
            {
                case VerificationPurpose.SignIn:
                    return Keep(_manager.CreateVerification(_accountId, Code)).VerificationId;
                case VerificationPurpose.PasswordChange:
                    var pending = new Verification
                    {
                        AccountId = _accountId, Purpose = purpose, SessionId = _session.SessionId,
                        ExpectedPasswordHash = "stored-password-fixture", NewPasswordHash = "replacement-password-fixture"
                    };
                    return Keep(_manager.CreatePasswordChangeVerification(pending, Code)).VerificationId;
                case VerificationPurpose.Registration:
                    var data = new RegistrationContext
                    {
                        Email = Recipient(purpose), Username = "Player", Name = "Player", PaternalSurname = "Garcia",
                        MaternalSurname = "Lopez", PasswordHash = "registration-password-fixture"
                    };
                    return Keep(_manager.CreateRegistrationVerification(data, Code)).VerificationId;
                default: throw new ArgumentOutOfRangeException(nameof(purpose));
            }
        }

        private Verification Resend(VerificationPurpose purpose, string id)
        {
            switch (purpose)
            {
                case VerificationPurpose.SignIn: return Keep(_authentication.ResendVerification(id));
                case VerificationPurpose.PasswordChange:
                    return Keep(_authentication.ResendPasswordChangeVerification(_session.SessionId, id));
                case VerificationPurpose.Registration: return Keep(_registration.ResendRegistrationVerification(id));
                default: throw new ArgumentOutOfRangeException(nameof(purpose));
            }
        }

        private Verification ReadActive(VerificationPurpose purpose, string id)
        {
            switch (purpose)
            {
                case VerificationPurpose.SignIn: return _manager.GetVerificationForResend(id);
                case VerificationPurpose.PasswordChange:
                    return _manager.GetPasswordChangeVerificationForResend(id, _session.SessionId);
                case VerificationPurpose.Registration: return _manager.GetRegistrationVerificationForResend(id);
                default: throw new ArgumentOutOfRangeException(nameof(purpose));
            }
        }

        private void Cancel(VerificationPurpose purpose, string id)
        {
            switch (purpose)
            {
                case VerificationPurpose.SignIn: _authentication.CancelVerification(id); break;
                case VerificationPurpose.PasswordChange: _authentication.CancelPasswordChangeVerification(_session.SessionId, id); break;
                case VerificationPurpose.Registration: _registration.CancelRegistrationVerification(id); break;
                default: throw new ArgumentOutOfRangeException(nameof(purpose));
            }
        }

        private void TryFailedDelivery(VerificationPurpose purpose, string original)
        {
            try
            {
                Resend(purpose, original);
            }
            catch (CommunicationException)
            {
                return;
            }
            throw new InvalidOperationException("The fixture should fail to deliver the replacement.");
        }

        private Verification Keep(Verification request)
        {
            _requests.Add(request.VerificationId);
            return request;
        }

        private string Recipient(VerificationPurpose purpose)
        {
            return purpose == VerificationPurpose.Registration ? "registration-" + _accountId + "@example.test" : Email;
        }

        private void Deliver(string recipient, string code)
        {
            _deliveries++;
            if (_deliveryError != null)
            {
                throw _deliveryError;
            }
            _deliveredEmail = recipient;
            _deliveredCode = code;
        }

        private static string VerificationError(Action operation)
        {
            return ServiceFaultCode.Read<VerificationFault>(operation, fault => fault.ErrorCode);
        }
    }
}
