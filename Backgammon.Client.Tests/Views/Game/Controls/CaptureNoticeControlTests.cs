using System;
using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Views.Game.Controls;

namespace Backgammon.Client.Tests.Views.Game.Controls
{
    [STATestClass]
    public sealed class CaptureNoticeControlTests
    {
        [TestMethod]
        public void ShowMessage_WhitespaceOnly_ThrowsArgumentException()
        {
            var control = new CaptureNoticeControl();

            Assert.Throws<ArgumentException>(() => control.ShowMessage(" "));
        }

        [TestMethod]
        public void ShowMessage_CaptureText_DisplaysTextAndRaisesCompletionAfterDisplay()
        {
            const string message = "Checker captured.";
            var control = new CaptureNoticeControl();
            var finishedNotifications = new List<object>();
            control.DisplayFinished += (sender, args) => finishedNotifications.Add(sender);

            control.ShowMessage(message);

            try
            {
                DispatcherWait.Until(() => finishedNotifications.Count > 0);
                Assert.AreEqual((message, 1, control),
                    (control.textBlockCaptureMessage.Text, finishedNotifications.Count, finishedNotifications[0]));
            }
            finally
            {
                control.StopNotice();
            }
        }
    }
}
