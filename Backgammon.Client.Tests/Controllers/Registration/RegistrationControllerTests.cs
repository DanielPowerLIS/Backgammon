using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Registration;
using Backgammon.Client.RegistrationReference;

using VerificationData = Backgammon.Client.RegistrationReference.Verification;

namespace Backgammon.Client.Tests.Controllers.Registration
{
    [TestClass]
    public sealed class RegistrationControllerTests
    {
        [TestMethod]
        [DataRow("short!")]
        [DataRow("PlayerPass9")]
        public async Task RegisterAccountAsync_UnacceptablePassword_ReportsPasswordField(string password)
        {
            Account account = CreateAccount();
            account.Password = password;
            var controller = new RegistrationController(data => throw new InvalidOperationException());

            InputValidationResult result = await controller.RegisterAccountAsync(account);

            Assert.AreEqual((false, ErrorCodes.InvalidPassword, nameof(Account.Password)),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public async Task RegisterAccountAsync_EmailWithUnderscoreInHost_ReportsInvalidEmail()
        {
            Account account = CreateAccount();
            account.Email = "player@bad_host.test";
            var controller = new RegistrationController(data => throw new InvalidOperationException());

            InputValidationResult result = await controller.RegisterAccountAsync(account);

            Assert.AreEqual((false, ErrorCodes.InvalidEmail, nameof(Account.Email)),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public async Task RegisterAccountAsync_NameAtMaxLength_ForwardsAccountAndStoresVerificationId()
        {
            Account account = CreateAccount();
            account.Name = new string('a', RegistrationLimits.TextFieldMaximumLength);
            Account sent = null;
            Task<VerificationData> Register(Account data)
            {
                sent = data;
                return Task.FromResult(new VerificationData { VerificationId = "registration-1" });
            }
            var controller = new RegistrationController(Register);

            InputValidationResult result = await controller.RegisterAccountAsync(account);

            Assert.AreEqual((true, account, "registration-1"), (result.IsValid, sent, controller.VerificationId));
        }

        [TestMethod]
        public async Task RegisterAccountAsync_RetryRejected_ClearsPreviousVerificationId()
        {
            var fault = new FaultException<RegistrationFault>(
                new RegistrationFault { ErrorCode = ErrorCodes.EmailAlreadyRegistered });
            int calls = 0;
            Task<VerificationData> Register(Account data)
            {
                calls++;
                return calls == 1 ? Task.FromResult(new VerificationData { VerificationId = "registration-1" }) :
                    Task.FromException<VerificationData>(fault);
            }
            var controller = new RegistrationController(Register);
            await controller.RegisterAccountAsync(CreateAccount());

            FaultException<RegistrationFault> actual = null;
            try
            {
                await controller.RegisterAccountAsync(CreateAccount());
            }
            catch (FaultException<RegistrationFault> error)
            {
                actual = error;
            }

            Assert.AreEqual((fault, string.Empty), (actual, controller.VerificationId));
        }

        [TestMethod]
        public async Task RegisterAccountAsync_MissingAccount_ReturnsRequiredFields()
        {
            var controller = new RegistrationController();

            InputValidationResult result = await controller.RegisterAccountAsync(null);

            Assert.AreEqual((false, ErrorCodes.RequiredFields, string.Empty),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public async Task RegisterAccountAsync_BlankPaternalSurname_IdentifiesMissingField()
        {
            var controller = new RegistrationController();
            Account account = CreateAccount();
            account.PaternalSurname = " ";

            InputValidationResult result = await controller.RegisterAccountAsync(account);

            Assert.AreEqual((false, ErrorCodes.RequiredFields, nameof(Account.PaternalSurname)),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public async Task RegisterAccountAsync_NameAboveLengthLimit_IdentifiesLongField()
        {
            var controller = new RegistrationController();
            Account account = CreateAccount();
            account.Name = new string('a', RegistrationLimits.TextFieldMaximumLength + 1);

            InputValidationResult result = await controller.RegisterAccountAsync(account);

            Assert.AreEqual((false, ErrorCodes.InvalidFieldLength, nameof(Account.Name)),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public async Task RegisterAccountAsync_EmailWithoutDomainSuffix_IdentifiesInvalidEmail()
        {
            var controller = new RegistrationController();
            Account account = CreateAccount();
            account.Email = "player@example";

            InputValidationResult result = await controller.RegisterAccountAsync(account);

            Assert.AreEqual((false, ErrorCodes.InvalidEmail, nameof(Account.Email)),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        [TestMethod]
        public async Task RegisterAccountAsync_UsernameContainsAtSign_IdentifiesInvalidUsername()
        {
            var controller = new RegistrationController();
            Account account = CreateAccount();
            account.Username = "player@board";

            InputValidationResult result = await controller.RegisterAccountAsync(account);

            Assert.AreEqual((false, ErrorCodes.InvalidUsername, nameof(Account.Username)),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        private static Account CreateAccount()
        {
            return new Account
            {
                Email = "player@example.test",
                Name = "Rosa",
                PaternalSurname = "Garcia",
                MaternalSurname = "Lopez",
                Username = "player",
                Password = "PlayerPass!"
            };
        }
    }
}
