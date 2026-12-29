using System;
using System.Data.Entity.Core;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Services;

using StoredAccount = Backgammon.Server.Persistence.Data.Account;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class RegistrationServiceTests
    {
        private const string Username = "Rosa";
        private const string Password = "sample-password!";

        private readonly AccountRepositoryStub _repository = new AccountRepositoryStub();
        private readonly VerificationManager _verifications = new VerificationManager();
        private RegistrationService _service;
        private string _email;
        private Verification _pending;
        private string _deliveredCode;
        private string _recipient;
        private StoredAccount _stored;

        public enum AccountField
        {
            EntireAccount,
            Email,
            Username,
            Password,
            Name,
            PaternalSurname,
            MaternalSurname
        }

        [TestInitialize]
        public void CreateService()
        {
            _email = "rosa+" + Guid.NewGuid().ToString("N") + "@example.com";
            _repository.IsEmailRegistered = email => false;
            _repository.IsUsernameRegistered = username => false;
            _repository.CreateAccount = StoreAccount;
            _service = new RegistrationService(_repository, DeliverCode);
        }

        [TestCleanup]
        public void DiscardPendingRegistration()
        {
            if (_pending != null)
            {
                _verifications.DiscardVerification(_pending.VerificationId);
            }
        }

        [TestMethod]
        [DataRow(AccountField.EntireAccount)]
        [DataRow(AccountField.Email)]
        [DataRow(AccountField.Username)]
        [DataRow(AccountField.Password)]
        [DataRow(AccountField.Name)]
        [DataRow(AccountField.PaternalSurname)]
        [DataRow(AccountField.MaternalSurname)]
        public void RegisterAccount_MissingRequiredField_RejectsBeforeEmailDelivery(AccountField missing)
        {
            Account account = BuildAccountWith(missing, " ");

            string code = ReadRegistrationFault(() => BeginRegistration(account));

            Assert.AreEqual((ErrorCodes.InvalidInput, (string)null), (code, _deliveredCode));
        }

        [TestMethod]
        [DataRow(AccountField.Username, "rosa@example.com")]
        [DataRow(AccountField.Email, "rosa@bad_host.example")]
        [DataRow(AccountField.Password, "short!")]
        [DataRow(AccountField.Password, "longpassword")]
        public void RegisterAccount_InvalidFormat_RejectsBeforeEmailDelivery(AccountField field, string input)
        {
            Account account = BuildAccountWith(field, input);

            string code = ReadRegistrationFault(() => BeginRegistration(account));

            Assert.AreEqual((ErrorCodes.InvalidInput, (string)null), (code, _deliveredCode));
        }

        [TestMethod]
        [DataRow(AccountField.Email)]
        [DataRow(AccountField.Username)]
        [DataRow(AccountField.Name)]
        [DataRow(AccountField.PaternalSurname)]
        [DataRow(AccountField.MaternalSurname)]
        public void RegisterAccount_TextFieldOverOneHundredCharacters_ReturnsInvalidInput(AccountField field)
        {
            string oversized = field == AccountField.Email
                ? "test@" + new string('a', 44) + "." + new string('b', 47) + ".com"
                : new string('x', 101);
            Account account = BuildAccountWith(field, oversized);

            string code = ReadRegistrationFault(() => BeginRegistration(account));

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        [TestMethod]
        [DataRow(true, ErrorCodes.EmailAlreadyRegistered)]
        [DataRow(false, ErrorCodes.UsernameAlreadyTaken)]
        public void RegisterAccount_WhenIdentifierIsAlreadyUsed_ReturnsSpecificFault(bool emailTaken, string expected)
        {
            _repository.IsEmailRegistered = email => emailTaken;
            _repository.IsUsernameRegistered = username => !emailTaken;
            Account account = ValidAccount();

            string code = ReadRegistrationFault(() => BeginRegistration(account));

            Assert.AreEqual((expected, (string)null), (code, _deliveredCode));
        }

        [TestMethod]
        public void ConfirmRegistration_SavesVerifiedAccountWithDefaultProfile()
        {
            Account account = ValidAccount();
            account.Email = "  " + _email + "  ";
            account.Username = "  " + Username + "  ";
            account.Name = "  Rosa  ";
            var passwords = new PasswordHashService();

            BeginRegistration(account);
            bool savedBeforeVerification = _stored != null;
            _service.ConfirmRegistration(_pending.VerificationId, _deliveredCode);

            Assert.AreEqual((false, _email, _email, Username, "Rosa", 0, 0, 1, true),
                (savedBeforeVerification, _recipient, _stored.Email, _stored.Profile.Username, _stored.Name,
                    _stored.Profile.Wins, _stored.Profile.Points, _stored.Profile.IdAvatarFK,
                    passwords.VerifyPassword(Password, _stored.Password)));
        }

        [TestMethod]
        public void ConfirmRegistration_WhenEmailWasRegisteredMeanwhile_RejectsBeforeSaving()
        {
            BeginRegistration(ValidAccount());
            _repository.IsEmailRegistered = email => true;

            string code = ReadRegistrationFault(
                () => _service.ConfirmRegistration(_pending.VerificationId, _deliveredCode));

            Assert.AreEqual((ErrorCodes.EmailAlreadyRegistered, (StoredAccount)null), (code, _stored));
        }

        [TestMethod]
        public void ConfirmRegistration_WhenAccountStorageFails_ReturnsServiceUnavailable()
        {
            _repository.CreateAccount = account => throw new EntityException("Account storage is unavailable.");
            BeginRegistration(ValidAccount());

            string code = ReadRegistrationFault(
                () => _service.ConfirmRegistration(_pending.VerificationId, _deliveredCode));

            Assert.AreEqual(ErrorCodes.ServiceUnavailable, code);
        }

        [TestMethod]
        public void CancelRegistration_PreventsConfirmationFromSavingAccount()
        {
            BeginRegistration(ValidAccount());
            _service.CancelRegistrationVerification(_pending.VerificationId);

            string code = ServiceFaultCode.Read<VerificationFault>(
                () => _service.ConfirmRegistration(_pending.VerificationId, _deliveredCode), fault => fault.ErrorCode);

            Assert.AreEqual((ErrorCodes.RequestNotFound, (StoredAccount)null), (code, _stored));
        }

        private void BeginRegistration(Account account)
        {
            _pending = _service.RegisterAccount(account);
        }

        private void StoreAccount(StoredAccount account)
        {
            _stored = account;
        }

        private void DeliverCode(string recipient, string code)
        {
            _recipient = recipient;
            _deliveredCode = code;
        }

        private static string ReadRegistrationFault(Action action)
        {
            return ServiceFaultCode.Read<RegistrationFault>(action, fault => fault.ErrorCode);
        }

        private Account BuildAccountWith(AccountField field, string value)
        {
            var account = ValidAccount();
            switch (field)
            {
                case AccountField.EntireAccount:
                    return null;
                case AccountField.Email:
                    account.Email = value;
                    break;
                case AccountField.Username:
                    account.Username = value;
                    break;
                case AccountField.Password:
                    account.Password = value;
                    break;
                case AccountField.Name:
                    account.Name = value;
                    break;
                case AccountField.PaternalSurname:
                    account.PaternalSurname = value;
                    break;
                case AccountField.MaternalSurname:
                    account.MaternalSurname = value;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(field));
            }
            return account;
        }

        private Account ValidAccount()
        {
            return new Account
            {
                Email = _email,
                Username = Username,
                Password = Password,
                Name = "Rosa",
                PaternalSurname = "Garcia",
                MaternalSurname = "Lopez"
            };
        }
    }
}
