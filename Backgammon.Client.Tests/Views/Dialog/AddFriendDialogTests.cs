using System.Windows;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Dialog;

namespace Backgammon.Client.Tests.Views.Dialog
{
    [STATestClass]
    public sealed class AddFriendDialogTests
    {
        private AddFriendDialog _dialog;

        [TestCleanup]
        public void CloseDialog()
        {
            _dialog?.Close();
        }

        [TestMethod]
        [DataRow(true, "")]
        [DataRow(false, "   ")]
        public void AddFriendClick_BlankIdentifier_ShowsRequiredMessage(bool byEmail, string identifier)
        {
            _dialog = new AddFriendDialog();
            _dialog.textBoxSearchValue.Text = identifier;
            Button add = byEmail ? _dialog.buttonAddByEmail : _dialog.buttonAddByCode;

            WpfViewInput.Click(add);

            Assert.AreEqual(Visibility.Visible, _dialog.textBlockRequiredMessage.Visibility);
        }

        [TestMethod]
        [DataRow(ErrorCodes.FriendRecipientNotFound, nameof(Resources.Message_FriendRequestRecipientNotFound))]
        [DataRow(ErrorCodes.CannotAddSelf, nameof(Resources.Message_FriendRequestToSelf))]
        [DataRow(ErrorCodes.FriendRequestAlreadyPending, nameof(Resources.Message_FriendRequestAlreadyPending))]
        public void GetSendErrorMessage_RejectedFriendRequest_UsesSpecificReason(string errorCode, string expectedKey)
        {
            string expected = Resources.ResourceManager.GetString(expectedKey, Resources.Culture);

            string message = AddFriendDialog.GetSendErrorMessage(errorCode);

            Assert.AreEqual(expected, message);
        }
    }
}
