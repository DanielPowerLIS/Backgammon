using System.Windows;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Verification;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    public sealed class VerificationCodeTests
    {
        private const string VerificationId = "verification-1";

        [TestMethod]
        [DataRow(VerificationPurpose.SignIn, ErrorCodes.InvalidCode,
            nameof(Resources.TextBlock_VerificationInvalidCodeMessage))]
        [DataRow(VerificationPurpose.SignIn, ErrorCodes.RequestExpired,
            nameof(Resources.TextBlock_VerificationExpiredMessage))]
        [DataRow(VerificationPurpose.PasswordChange, ErrorCodes.RequestExpired,
            nameof(Resources.TextBlock_PasswordChangeVerificationExpiredMessage))]
        [DataRow(VerificationPurpose.Registration, ErrorCodes.RequestExpired,
            nameof(Resources.TextBlock_RegistrationVerificationExpiredMessage))]
        [DataRow(VerificationPurpose.SignIn, ErrorCodes.AttemptsExhausted,
            nameof(Resources.TextBlock_VerificationAttemptsExhaustedMessage))]
        [DataRow(VerificationPurpose.PasswordChange, ErrorCodes.AttemptsExhausted,
            nameof(Resources.TextBlock_PasswordChangeVerificationAttemptsExhaustedMessage))]
        [DataRow(VerificationPurpose.Registration, ErrorCodes.AttemptsExhausted,
            nameof(Resources.TextBlock_RegistrationVerificationAttemptsExhaustedMessage))]
        [DataRow(VerificationPurpose.SignIn, ErrorCodes.RequestNotFound,
            nameof(Resources.TextBlock_VerificationRequestNotFoundMessage))]
        [DataRow(VerificationPurpose.PasswordChange, ErrorCodes.AccessDenied,
            nameof(Resources.TextBlock_PasswordChangeVerificationRequestNotFoundMessage))]
        [DataRow(VerificationPurpose.Registration, ErrorCodes.InvalidRequest,
            nameof(Resources.TextBlock_RegistrationVerificationRequestNotFoundMessage))]
        [DataRow(VerificationPurpose.SignIn, ErrorCodes.ResendTooSoon,
            nameof(Resources.TextBlock_VerificationResendTooSoonMessage))]
        [DataRow(VerificationPurpose.SignIn, "UnknownError", nameof(Resources.TextBlock_VerificationUnavailableMessage))]
        public void GetVerificationErrorMessage_ServiceFault_UsesMessageForItsPurpose(
            VerificationPurpose purpose, string errorCode, string expectedKey)
        {
            var page = new VerificationCode(VerificationId, purpose);
            string expected = Resources.ResourceManager.GetString(expectedKey, Resources.Culture);

            string message = page.GetVerificationErrorMessage(errorCode);

            Assert.AreEqual(expected, message);
        }

        [TestMethod]
        [DataRow(0, "ABC123", "ABC123")]
        [DataRow(2, "X", "12X456")]
        [DataRow(4, "ABCD", "1234AB")]
        public void TextInput_StartsAtSelectedBox_ReplacesCharactersUntilLastBox(
            int startIndex, string inputText, string expectedCode)
        {
            var page = new VerificationCode(VerificationId, VerificationPurpose.SignIn);
            TextBox[] inputs = GetInputs(page);
            for (int index = 0; index < inputs.Length; index++)
            {
                inputs[index].Text = (index + 1).ToString();
            }

            bool handled = WpfViewInput.Type(inputs[startIndex], inputText);

            Assert.AreEqual((true, expectedCode), (handled, page.GetCode()));
        }

        [TestMethod]
        public void Paste_UnicodeText_DistributesCodeAndCancelsDefaultPaste()
        {
            var page = new VerificationCode(VerificationId, VerificationPurpose.Registration);
            var data = new DataObject(DataFormats.UnicodeText, "ZX704B");

            bool canceled = WpfViewInput.Paste(page.textBoxDigit1, data, DataFormats.UnicodeText);

            Assert.AreEqual((true, "ZX704B"), (canceled, page.GetCode()));
        }

        [TestMethod]
        public void Paste_DataWithoutText_CancelsDefaultPasteAndKeepsCode()
        {
            const string format = "VerificationTestBytes";
            var page = new VerificationCode(VerificationId, VerificationPurpose.Registration);
            page.textBoxDigit1.Text = "A";
            var data = new DataObject(format, new byte[] { 1, 2 });

            bool canceled = WpfViewInput.Paste(page.textBoxDigit1, data, format);

            Assert.AreEqual((true, "A"), (canceled, page.GetCode()));
        }

        [TestMethod]
        public void GetCode_BoxesHaveGaps_CombinesEnteredCharactersInOrder()
        {
            var page = new VerificationCode(VerificationId, VerificationPurpose.PasswordChange);
            page.textBoxDigit1.Text = "X";
            page.textBoxDigit3.Text = "4";
            page.textBoxDigit6.Text = "B";

            string code = page.GetCode();

            Assert.AreEqual("X4B", code);
        }

        private static TextBox[] GetInputs(VerificationCode page)
        {
            return new[]
            {
                page.textBoxDigit1, page.textBoxDigit2, page.textBoxDigit3,
                page.textBoxDigit4, page.textBoxDigit5, page.textBoxDigit6
            };
        }
    }
}
