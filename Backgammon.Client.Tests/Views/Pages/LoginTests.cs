using System.Collections.Generic;
using System.Windows;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    public sealed class LoginTests
    {
        [TestMethod]
        [DataRow("", Visibility.Visible)]
        [DataRow("NewPassword!", Visibility.Collapsed)]
        public void PasswordChanged_PlaceholderReflectsWhetherInputIsEmpty(string password, Visibility expected)
        {
            var page = new Login();
            page.passwordBoxPassword.Password = "PreviousPassword!";

            page.passwordBoxPassword.Password = password;

            Assert.AreEqual(expected, page.textBlockPasswordPlaceholder.Visibility);
        }

        [TestMethod]
        [DataRow(" ", "SamplePassword!")]
        [DataRow("rosa@example.test", "")]
        public void SignInClick_MissingCredentials_ShowsRequiredFieldsNotice(string identifier, string password)
        {
            var notices = new List<(string Title, string Message)>();
            var page = new Login((title, message) => notices.Add((title, message)));
            page.textBoxUsernameOrEmail.Text = identifier;
            page.passwordBoxPassword.Password = password;

            WpfViewInput.Click(page.buttonSignIn);

            var expected = new[] { (Resources.TextBlock_RequiredFieldsTitle, Resources.TextBlock_RequiredFieldsMessage) };
            CollectionAssert.AreEqual(expected, notices);
        }

        [TestMethod]
        [DataRow(ErrorCodes.InvalidInput, nameof(Resources.TextBlock_RequiredFieldsTitle),
            nameof(Resources.TextBlock_RequiredFieldsMessage))]
        [DataRow(ErrorCodes.InvalidCredentials, nameof(Resources.TextBlock_LoginInvalidCredentialsTitle),
            nameof(Resources.TextBlock_LoginInvalidCredentialsMessage))]
        [DataRow(ErrorCodes.ServiceUnavailable, nameof(Resources.TextBlock_LoginConnectionErrorTitle),
            nameof(Resources.TextBlock_LoginConnectionErrorMessage))]
        [DataRow("UnmappedError", nameof(Resources.TextBlock_LoginConnectionErrorTitle),
            nameof(Resources.TextBlock_LoginConnectionErrorMessage))]
        public void GetAuthenticationMessage_AuthenticationFails_SelectsLocalizedNotice(
            string code, string titleKey, string messageKey)
        {
            string title = Resources.ResourceManager.GetString(titleKey, Resources.Culture);
            string message = Resources.ResourceManager.GetString(messageKey, Resources.Culture);

            var notice = Login.GetAuthenticationMessage(code);

            Assert.AreEqual((title, message), notice);
        }
    }
}
