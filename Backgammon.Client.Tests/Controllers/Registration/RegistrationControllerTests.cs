using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Registration;
using Backgammon.Client.RegistrationReference;

namespace Backgammon.Client.Tests.Controllers.Registration
{
    [TestClass]
    public sealed class RegistrationControllerTests
    {
        // CP-041.
        [TestMethod]
        public async Task RegisterAccountAsync_MissingAccount_ReturnsRequiredFields()
        {
            var controller = new RegistrationController();

            InputValidationResult result = await controller.RegisterAccountAsync(null);

            Assert.AreEqual((false, ErrorCodes.RequiredFields, string.Empty),
                (result.IsValid, result.ErrorCode, result.FieldName));
        }

        // CP-042.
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

        // CP-043.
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

        // CP-044.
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

        // CP-045.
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
