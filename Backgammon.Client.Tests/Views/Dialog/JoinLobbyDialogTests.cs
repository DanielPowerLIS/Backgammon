using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Views.Dialog;

namespace Backgammon.Client.Tests.Views.Dialog
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class JoinLobbyDialogTests
    {
        private const string RoomCode = "AbC123";
        private JoinLobbyDialog _dialog;
        private bool _closed;

        [TestInitialize]
        public void OpenDialog()
        {
            WpfTestApplication.LoadResources();
            _dialog = new JoinLobbyDialog();
            _dialog.Closed += (sender, args) => _closed = true;
            _dialog.textBoxRoomCode.Text = RoomCode;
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
        public void JoinClick_PublishesCodeFromTextBox()
        {
            WpfViewInput.Click(_dialog.buttonJoin);

            Assert.AreEqual(_dialog.textBoxRoomCode.Text, _dialog.RoomCode);
        }

        [TestMethod]
        public void JoinClick_ConfirmsAndClosesDialog()
        {
            WpfViewInput.Click(_dialog.buttonJoin);

            Assert.AreEqual((true, true), (_dialog.IsConfirmed, _closed));
        }

        [TestMethod]
        public void Close_WithoutSubmitting_LeavesCodeUnconfirmed()
        {
            _dialog.Close();

            Assert.AreEqual((false, (string)null), (_dialog.IsConfirmed, _dialog.RoomCode));
        }
    }
}
