using System;
using System.Windows;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Views.Game.Controls;

namespace Backgammon.Client.Tests.Views.Game.Controls
{
    [STATestClass]
    public sealed class MatchStartControlTests
    {
        private const string WaitingText = "Waiting for the other player.";
        private const string CountdownText = "The match will begin in";
        private MatchStartControl _control;

        [TestInitialize]
        public void CreateControl()
        {
            _control = new MatchStartControl();
        }

        [TestCleanup]
        public void StopCountdown()
        {
            _control?.StopCountdown();
        }

        [TestMethod]
        public void ShowWaiting_PreviousCountdownRunning_ReplacesTextAndHidesTimer()
        {
            _control.StartCountdown(CountdownText, TimeSpan.FromSeconds(3));

            _control.ShowWaiting(WaitingText);

            Assert.AreEqual((WaitingText, Visibility.Collapsed, string.Empty),
                (_control.textBlockAnnouncement.Text, _control.textBlockCountdown.Visibility,
                    _control.textBlockCountdown.Text));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(-100)]
        public void StartCountdown_NonPositiveDuration_ShowsZeroImmediately(int milliseconds)
        {
            _control.StartCountdown(CountdownText, TimeSpan.FromMilliseconds(milliseconds));

            Assert.AreEqual((CountdownText, Visibility.Visible, "0"),
                (_control.textBlockAnnouncement.Text, _control.textBlockCountdown.Visibility,
                    _control.textBlockCountdown.Text));
        }

        [TestMethod]
        public void StartCountdown_PositiveDuration_UpdatesToZeroAtEnd()
        {
            _control.StartCountdown(CountdownText, TimeSpan.FromMilliseconds(800));
            string startingText = _control.textBlockCountdown.Text;

            DispatcherWait.Until(() => _control.textBlockCountdown.Text == "0");

            Assert.AreEqual(("1", "0"), (startingText, _control.textBlockCountdown.Text));
        }
    }
}
