using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Properties;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Models;

namespace Backgammon.Client.Tests.Views.Dialog
{
    [STATestClass]
    public sealed class AlertDialogTests
    {
        private AlertDialog _dialog;

        [TestCleanup]
        public void CloseDialog()
        {
            _dialog?.Close();
        }

        [TestMethod]
        [DataRow(AlertType.Normal, "#FFF19CFF", "#FF00D9FF")]
        [DataRow(AlertType.Error, "#FFFF3B4F", "#FFFF3B4F")]
        public void Constructor_AlertType_AppliesNoticeTextAndColors(AlertType type, string accent, string border)
        {
            const string heading = "Test heading";
            const string message = "Test message";

            _dialog = new AlertDialog(heading, message, type);

            Assert.AreEqual((Resources.TextBlock_Backgammon, heading, message, accent, accent, border),
                (_dialog.Title, _dialog.textBlockTitle.Text, _dialog.textBlockMessage.Text,
                    _dialog.textBlockTitle.Foreground.ToString(), _dialog.buttonAccept.Foreground.ToString(),
                    _dialog.buttonAccept.BorderBrush.ToString()));
        }

        [TestMethod]
        public void AcceptButton_Click_ClosesAlert()
        {
            _dialog = new AlertDialog("Heading", "Message", AlertType.Normal);
            int closed = 0;
            _dialog.Closed += (sender, args) => closed++;

            WpfViewInput.Click(_dialog.buttonAccept);

            if (closed != 0)
            {
                _dialog = null;
            }
            Assert.AreEqual(1, closed);
        }
    }
}
