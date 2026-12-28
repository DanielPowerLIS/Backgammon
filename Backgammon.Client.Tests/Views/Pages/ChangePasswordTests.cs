using System.Windows;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class ChangePasswordTests
    {
        [TestMethod]
        [DataRow(0, "", Visibility.Visible)]
        [DataRow(0, "NewPassword!", Visibility.Collapsed)]
        [DataRow(1, "", Visibility.Visible)]
        [DataRow(1, "NewPassword!", Visibility.Collapsed)]
        [DataRow(2, "", Visibility.Visible)]
        [DataRow(2, "NewPassword!", Visibility.Collapsed)]
        public void PasswordChanged_MatchingPlaceholderFollowsInput(int inputIndex, string password, Visibility expected)
        {
            WpfTestApplication.LoadResources();
            var page = new ChangePassword();
            var fields = new (PasswordBox Input, TextBlock Placeholder)[]
            {
                (page.passwordBoxCurrentPassword, page.textBlockCurrentPasswordPlaceholder),
                (page.passwordBoxNewPassword, page.textBlockNewPasswordPlaceholder),
                (page.passwordBoxConfirmPassword, page.textBlockConfirmPasswordPlaceholder)
            };
            var selected = fields[inputIndex];
            selected.Input.Password = "PreviousPassword!";

            selected.Input.Password = password;

            Assert.AreEqual(expected, selected.Placeholder.Visibility);
        }

        [TestMethod]
        public void ClearPasswordInputs_FieldsHaveValues_RemovesAllThreePasswords()
        {
            WpfTestApplication.LoadResources();
            var page = new ChangePassword();
            page.passwordBoxCurrentPassword.Password = "OldPassword!";
            page.passwordBoxNewPassword.Password = "NewPassword!";
            page.passwordBoxConfirmPassword.Password = "NewPassword!";

            page.ClearPasswordInputs();

            Assert.AreEqual((string.Empty, string.Empty, string.Empty),
                (page.passwordBoxCurrentPassword.Password, page.passwordBoxNewPassword.Password,
                    page.passwordBoxConfirmPassword.Password));
        }

        [TestMethod]
        [DataRow(ErrorCodes.InvalidCredentials, "", nameof(Resources.TextBlock_LoginIncorrectPasswordTitle),
            nameof(Resources.TextBlock_LoginIncorrectPasswordMessage), "currentPassword")]
        [DataRow(ErrorCodes.InvalidPassword, "", nameof(Resources.TextBlock_InvalidPasswordTitle),
            nameof(Resources.TextBlock_InvalidPasswordMessage), "newPassword")]
        [DataRow(ErrorCodes.PasswordMismatch, "confirmPassword", nameof(Resources.TextBlock_InvalidPasswordTitle),
            nameof(Resources.TextBlock_PasswordMismatchMessage), "confirmPassword")]
        [DataRow(ErrorCodes.AccessDenied, "", nameof(Resources.Title_SessionError),
            nameof(Resources.TextBlock_PasswordChangeAccountRequiredMessage), "")]
        [DataRow(ErrorCodes.ServiceUnavailable, "", nameof(Resources.Title_ConnectionError),
            nameof(Resources.TextBlock_PasswordChangeUnavailableMessage), "")]
        public void GetPasswordChangeMessage_ChangeRejected_IdentifiesNoticeAndField(
            string code, string field, string titleKey, string messageKey, string expectedField)
        {
            string title = Resources.ResourceManager.GetString(titleKey, Resources.Culture);
            string message = Resources.ResourceManager.GetString(messageKey, Resources.Culture);

            var notice = ChangePassword.GetPasswordChangeMessage(code, field);

            Assert.AreEqual((title, message, expectedField), notice);
        }
    }
}
