using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Views.Dialog;

namespace Backgammon.Client.Tests.Views.Dialog
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class ConfirmationDialogTests
    {
        private const string Title = "Leave the lobby?";
        private const string Message = "Your opponent will be notified.";
        private ConfirmationDialog _dialog;

        [TestInitialize]
        public void OpenDialog()
        {
            WpfTestApplication.LoadResources();
            _dialog = new ConfirmationDialog(Title, Message);
        }

        [TestCleanup]
        public void CloseDialog()
        {
            _dialog?.Close();
        }

        [TestMethod]
        public void OpenDialog_DisplaysQuestionAndConsequence()
        {
            Assert.AreEqual((Title, Message), (_dialog.textBlockTitle.Text, _dialog.textBlockMessage.Text));
        }

        [TestMethod]
        public void ShowOver_WithNoOwner_RejectsRequestBeforeShowingDialog()
        {
            Assert.Throws<ArgumentNullException>(() => _dialog.ShowOver(null));
        }
    }
}
