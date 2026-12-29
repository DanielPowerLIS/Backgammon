using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Net.Sockets;
using System.Threading;

using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Services;

using Account = Backgammon.Server.Services.Data.Accounts.Account;
using AuthenticationFault = Backgammon.Server.Services.Data.Accounts.AuthenticationFault;
using Credentials = Backgammon.Server.Services.Data.Accounts.Credentials;
using RegistrationContext = Backgammon.Server.Services.Data.Accounts.RegistrationContext;
using RegistrationFault = Backgammon.Server.Services.Data.Accounts.RegistrationFault;
using Verification = Backgammon.Server.Services.Data.Accounts.Verification;
using VerificationPurpose = Backgammon.Server.Services.Data.Accounts.VerificationPurpose;
using StoredAccount = Backgammon.Server.Persistence.Data.Account;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class VerificationDeliveryFlowTests
    {
        private const string Email = "player@example.test";
        private const string Password = "password-fixture!";
        private const string PreviousCode = "AB1234";
        private const string CodePrefix = "Your verification code is: ";
        private static readonly int CodeOffset = CodePrefix.Length;
        private static readonly string StoredPassword = new PasswordHashService().HashPassword(Password);
        private static int _lastAccountId = 610000;
        private readonly List<string> _pendingIds = new List<string>();
        private readonly string _registrationEmail = Guid.NewGuid().ToString("N") + "@example.test";
        private readonly AccountRepositoryStub _repository = new AccountRepositoryStub();
        private VerificationManager _verificationManager;
        private DateTime _now = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
        private Exception _deliveryError;
        private string _recipient;
        private string _subject;
        private string _body;
        private int _deliveries;
        private int _accountId;
        private StoredAccount _savedAccount;

        public enum DeliveryFailure
        {
            Configuration,
            Address,
            Socket,
            TlsHandshake,
            Sasl,
            Authentication,
            SmtpCommand,
            SmtpProtocol,
            ConnectionIo,
            StartTlsUnavailable
        }

        [TestInitialize]
        public void PrepareServices()
        {
            _verificationManager = new VerificationManager(() => _now);
            _accountId = Interlocked.Increment(ref _lastAccountId);
            var account = new StoredAccount
            {
                IdAccountPK = _accountId,
                Email = Email,
                Password = StoredPassword,
                Profile = new Profile { IdProfilePK = _accountId, Username = "Player" }
            };
            _repository.FindAccounts = identifier => new List<StoredAccount> { account };
            _repository.FindById = id => account;
            _repository.IsEmailRegistered = email => false;
            _repository.IsUsernameRegistered = username => false;
            _repository.CreateAccount = result => _savedAccount = result;
        }

        [TestCleanup]
        public void DiscardPendingVerifications()
        {
            foreach (string id in _pendingIds)
            {
                _verificationManager.DiscardVerification(id);
            }
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void SignIn_DeliversCodeToAccountEmailAndReturnsVerification()
        {
            var service = CreateAuthentication();

            Verification verification = Keep(service.SignIn(ValidCredentials()));

            Assert.AreEqual((Email, "Backgammon verification code", CodePrefix, 6,
                VerificationPurpose.SignIn, 1),
                (_recipient, _subject, _body.Substring(0, CodeOffset), _body.Length - CodeOffset,
                    verification.Purpose, _deliveries));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void RegisterAccount_WithDelivery_ReturnsVerificationForSubmittedEmail()
        {
            var service = CreateRegistration();

            Verification verification = Keep(service.RegisterAccount(ValidRegistration()));

            Assert.AreEqual((_registrationEmail, "Backgammon verification code", "Your verification code is: ", 6,
                VerificationPurpose.Registration, 1),
                (_recipient, _subject, _body.Substring(0, CodeOffset), _body.Length - CodeOffset,
                    verification.Purpose, _deliveries));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(DeliveryFailure.Configuration)]
        [DataRow(DeliveryFailure.Address)]
        [DataRow(DeliveryFailure.Socket)]
        [DataRow(DeliveryFailure.TlsHandshake)]
        [DataRow(DeliveryFailure.Sasl)]
        [DataRow(DeliveryFailure.Authentication)]
        [DataRow(DeliveryFailure.SmtpCommand)]
        [DataRow(DeliveryFailure.SmtpProtocol)]
        [DataRow(DeliveryFailure.ConnectionIo)]
        [DataRow(DeliveryFailure.StartTlsUnavailable)]
        public void ResendSignIn_DeliveryFails_ReportsServiceUnavailable(DeliveryFailure failure)
        {
            _deliveryError = CreateError(failure);
            var service = CreateAuthentication();
            Verification pending = Keep(_verificationManager.CreateVerification(_accountId, PreviousCode));
            _now = _now.AddSeconds(31);

            string code = ReadAuthenticationFault(() => Keep(service.ResendVerification(pending.VerificationId)));

            Assert.AreEqual((ErrorCodes.ServiceUnavailable, 1), (code, _deliveries));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(DeliveryFailure.Configuration)]
        [DataRow(DeliveryFailure.Address)]
        [DataRow(DeliveryFailure.Socket)]
        [DataRow(DeliveryFailure.TlsHandshake)]
        [DataRow(DeliveryFailure.Sasl)]
        [DataRow(DeliveryFailure.Authentication)]
        [DataRow(DeliveryFailure.SmtpCommand)]
        [DataRow(DeliveryFailure.SmtpProtocol)]
        [DataRow(DeliveryFailure.ConnectionIo)]
        [DataRow(DeliveryFailure.StartTlsUnavailable)]
        public void ResendRegistration_DeliveryFails_ReportsServiceUnavailable(DeliveryFailure failure)
        {
            _deliveryError = CreateError(failure);
            var service = CreateRegistration();
            var context = new RegistrationContext
            {
                Email = _registrationEmail,
                Username = "Player",
                Name = "Rosa",
                PaternalSurname = "Garcia",
                MaternalSurname = "Lopez",
                PasswordHash = "stored-registration-fixture"
            };
            Verification pending = Keep(_verificationManager.CreateRegistrationVerification(context, PreviousCode));
            _now = _now.AddSeconds(31);

            string code = ReadRegistrationFault(() => Keep(service.ResendRegistrationVerification(pending.VerificationId)));

            Assert.AreEqual((ErrorCodes.ServiceUnavailable, 1), (code, _deliveries));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void RegisterAccount_DeliveryRecovers_LaterRequestCanBeConfirmed()
        {
            var service = CreateRegistration();
            var registration = ValidRegistration();
            _deliveryError = new IOException("Email delivery failed.");

            string firstError = ReadRegistrationFault(() => Keep(service.RegisterAccount(registration)));
            _now = _now.AddSeconds(31);
            _deliveryError = null;
            Verification retried = Keep(service.RegisterAccount(registration));
            service.ConfirmRegistration(retried.VerificationId, _body.Substring(CodeOffset));

            Assert.AreEqual((ErrorCodes.ServiceUnavailable, 2, _registrationEmail),
                (firstError, _deliveries, _savedAccount?.Email));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void ResendSignIn_DeliveryFails_OriginalVerificationRemainsActive()
        {
            var service = CreateAuthentication();
            Verification original = Keep(_verificationManager.CreateVerification(_accountId, PreviousCode));
            _now = _now.AddSeconds(31);
            _deliveryError = new SmtpProtocolException("Server response was incomplete.");

            string error = ReadAuthenticationFault(() => Keep(service.ResendVerification(original.VerificationId)));
            Verification active = _verificationManager.GetVerificationForResend(original.VerificationId);

            Assert.AreEqual((ErrorCodes.ServiceUnavailable, original.VerificationId, 1),
                (error, active.VerificationId, _deliveries));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void SignIn_InitialDeliveryFails_ReturnsServiceUnavailable()
        {
            _deliveryError = new IOException("Email delivery failed.");
            var service = CreateAuthentication();

            string code = ReadAuthenticationFault(() => Keep(service.SignIn(ValidCredentials())));

            Assert.AreEqual((ErrorCodes.ServiceUnavailable, 1), (code, _deliveries));
        }

        private AuthenticationService CreateAuthentication()
        {
            return new AuthenticationService(_repository, verificationManager: _verificationManager, deliverEmail: Deliver);
        }

        private RegistrationService CreateRegistration()
        {
            return new RegistrationService(_repository, verificationManager: _verificationManager, deliverEmail: Deliver);
        }

        private Verification Keep(Verification verification)
        {
            _pendingIds.Add(verification.VerificationId);
            return verification;
        }

        private void Deliver(string recipient, string subject, string body)
        {
            _deliveries++;
            if (_deliveryError != null)
            {
                throw _deliveryError;
            }

            _recipient = recipient;
            _subject = subject;
            _body = body;
        }

        private static Credentials ValidCredentials()
        {
            return new Credentials { Identifier = Email, Password = Password };
        }

        private Account ValidRegistration()
        {
            return new Account
            {
                Email = _registrationEmail,
                Username = "Player",
                Password = Password,
                Name = "Rosa",
                PaternalSurname = "Garcia",
                MaternalSurname = "Lopez"
            };
        }

        private static string ReadAuthenticationFault(Action operation)
        {
            return ServiceFaultCode.Read<AuthenticationFault>(operation, fault => fault.ErrorCode);
        }

        private static string ReadRegistrationFault(Action operation)
        {
            return ServiceFaultCode.Read<RegistrationFault>(operation, fault => fault.ErrorCode);
        }

        private static Exception CreateError(DeliveryFailure failure)
        {
            switch (failure)
            {
                case DeliveryFailure.Configuration:
                    return new ConfigurationErrorsException("Email setting is missing.");
                case DeliveryFailure.Address:
                    return new ParseException("Invalid recipient address.", 0, 0);
                case DeliveryFailure.Socket:
                    return new SocketException((int)SocketError.HostUnreachable);
                case DeliveryFailure.TlsHandshake:
                    return new SslHandshakeException("Email server handshake failed.");
                case DeliveryFailure.Sasl:
                    return new SaslException("PLAIN", SaslErrorCode.InvalidChallenge, "Invalid server challenge.");
                case DeliveryFailure.Authentication:
                    return new AuthenticationException("Email provider rejected credentials.");
                case DeliveryFailure.SmtpCommand:
                    return new SmtpCommandException(SmtpErrorCode.MessageNotAccepted,
                        SmtpStatusCode.TransactionFailed, "Email provider rejected message.");
                case DeliveryFailure.SmtpProtocol:
                    return new SmtpProtocolException("Email provider response was invalid.");
                case DeliveryFailure.ConnectionIo:
                    return new IOException("Email connection dropped.");
                case DeliveryFailure.StartTlsUnavailable:
                    return new NotSupportedException("Email provider requires a different transport.");
                default:
                    throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }
    }
}
