using System.Windows;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Registration;
using Backgammon.Client.Properties;
using Backgammon.Client.RegistrationReference;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    public sealed class AccountRegistrationTests
    {
        [TestMethod]
        public void BuildAccountInformation_FieldsHaveOuterSpaces_TrimsTextButKeepsExactPassword()
        {
            var page = new AccountRegistration();
            page.textBoxEmail.Text = "  rosa@example.test ";
            page.textBoxUsername.Text = " Rosa ";
            page.textBoxFirstName.Text = " Rosa María ";
            page.textBoxPaternalLastName.Text = " Pérez ";
            page.textBoxMaternalLastName.Text = " Santiago ";
            page.passwordBoxPassword.Password = "  SamplePassword! ";

            Account account = page.BuildAccountInformation();

            Assert.AreEqual(("rosa@example.test", "Rosa", "Rosa María", "Pérez", "Santiago", "  SamplePassword! "),
                (account.Email, account.Username, account.Name, account.PaternalSurname, account.MaternalSurname,
                    account.Password));
        }

        [TestMethod]
        public void BuildAccountInformation_WhitespaceOnlyNames_SendsEmptyNamesForValidation()
        {
            var page = new AccountRegistration();
            page.textBoxFirstName.Text = "   ";
            page.textBoxPaternalLastName.Text = " ";
            page.textBoxMaternalLastName.Text = "  ";

            Account account = page.BuildAccountInformation();

            Assert.AreEqual((string.Empty, string.Empty, string.Empty),
                (account.Name, account.PaternalSurname, account.MaternalSurname));
        }

        [TestMethod]
        [DataRow("", Visibility.Visible)]
        [DataRow("NewPassword!", Visibility.Collapsed)]
        public void PasswordChanged_PlaceholderReflectsWhetherInputIsEmpty(string password, Visibility expected)
        {
            var page = new AccountRegistration();
            page.passwordBoxPassword.Password = "PreviousPassword!";

            page.passwordBoxPassword.Password = password;

            Assert.AreEqual(expected, page.textBlockPasswordPlaceholder.Visibility);
        }

        [TestMethod]
        [DataRow(ErrorCodes.RequiredFields, nameof(Resources.TextBlock_RequiredFieldsTitle),
            nameof(Resources.TextBlock_RequiredFieldsMessage))]
        [DataRow(ErrorCodes.InvalidEmail, nameof(Resources.TextBlock_InvalidEmailTitle),
            nameof(Resources.TextBlock_InvalidEmailMessage))]
        [DataRow(ErrorCodes.InvalidUsername, nameof(Resources.TextBlock_InvalidUsernameTitle),
            nameof(Resources.TextBlock_InvalidUsernameMessage))]
        [DataRow(ErrorCodes.InvalidPassword, nameof(Resources.TextBlock_InvalidPasswordTitle),
            nameof(Resources.TextBlock_InvalidPasswordMessage))]
        [DataRow(ErrorCodes.InvalidInput, nameof(Resources.TextBlock_RegistrationInvalidInputTitle),
            nameof(Resources.TextBlock_RegistrationInvalidInputMessage))]
        public void GetLocalValidationMessage_InvalidAccountFields_SelectsSpecificNotice(
            string code, string titleKey, string messageKey)
        {
            string title = Resources.ResourceManager.GetString(titleKey, Resources.Culture);
            string message = Resources.ResourceManager.GetString(messageKey, Resources.Culture);

            var notice = AccountRegistration.GetLocalValidationMessage(code);

            Assert.AreEqual((title, message), notice);
        }

        [TestMethod]
        public void GetLocalValidationMessage_FieldTooLong_IncludesConfiguredLimit()
        {
            string message = string.Format(
                Resources.TextBlock_InvalidFieldLengthMessage, RegistrationLimits.TextFieldMaximumLength);

            var notice = AccountRegistration.GetLocalValidationMessage(ErrorCodes.InvalidFieldLength);

            Assert.AreEqual((Resources.TextBlock_InvalidFieldLengthTitle, message), notice);
        }

        [TestMethod]
        [DataRow(ErrorCodes.EmailAlreadyRegistered, nameof(Resources.TextBlock_EmailAlreadyUsedTitle),
            nameof(Resources.TextBlock_EmailAlreadyUsedMessage), nameof(Account.Email))]
        [DataRow(ErrorCodes.UsernameAlreadyTaken, nameof(Resources.TextBlock_UsernameAlreadyUsedTitle),
            nameof(Resources.TextBlock_UsernameAlreadyUsedMessage), nameof(Account.Username))]
        [DataRow(ErrorCodes.InvalidInput, nameof(Resources.TextBlock_RegistrationInvalidInputTitle),
            nameof(Resources.TextBlock_RegistrationInvalidInputMessage), "")]
        [DataRow(ErrorCodes.ServiceUnavailable, nameof(Resources.TextBlock_VerificationErrorTitle),
            nameof(Resources.TextBlock_VerificationUnavailableMessage), "")]
        public void GetRegistrationFaultFeedback_RequestRejected_IdentifiesNoticeAndField(
            string code, string titleKey, string messageKey, string inputField)
        {
            string title = Resources.ResourceManager.GetString(titleKey, Resources.Culture);
            string message = Resources.ResourceManager.GetString(messageKey, Resources.Culture);

            var feedback = AccountRegistration.GetRegistrationFaultFeedback(code);

            Assert.AreEqual((title, message, inputField), feedback);
        }
    }
}
