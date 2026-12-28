using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Views.Dialog;

namespace Backgammon.Client.Tests.Views.Dialog
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class AccountDialogTests
    {
        private const string Heading = "Account access";
        private const string Message = "Check your connection.";
        private AccountDialog _dialog;
        private bool _closed;

        [TestInitialize]
        public void OpenDialog()
        {
            WpfTestApplication.LoadResources();
            _dialog = new AccountDialog(Heading, Message);
            _dialog.Closed += (sender, args) => _closed = true;
        }

        [TestCleanup]
        public void CloseDialog()
        {
            if (!_closed)
            {
                _dialog?.Close();
            }
        }

        [TestMethod]
        public void OpenDialog_DisplaysSuppliedHeadingAndInstructions()
        {
            Assert.AreEqual((Heading, Message), (_dialog.textBlockHeading.Text, _dialog.textBlockMessage.Text));
        }

        [TestMethod]
        public void ShowOver_WithNoOwner_RejectsRequestBeforeShowingDialog()
        {
            Assert.Throws<ArgumentNullException>(() => _dialog.ShowOver(null));
        }

        [TestMethod]
        public void CloseClick_DismissesAccountDialog()
        {
            WpfViewInput.Click(_dialog.buttonClose);

            Assert.IsTrue(_closed);
        }
    }
}
