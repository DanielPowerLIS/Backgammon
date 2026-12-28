using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.GameReference;
using Backgammon.Client.Views.Game.Controls;

namespace Backgammon.Client.Tests.Views.Game.Controls
{
    [STATestClass]
    public sealed class MatchClockControlTests
    {
        [TestMethod]
        public void ApplyClock_MissingState_ThrowsArgumentNullException()
        {
            var control = new MatchClockControl();

            Assert.Throws<ArgumentNullException>(() => control.ApplyClock(null, true, true));
        }

        [TestMethod]
        [DataRow(true, "01:15")]
        [DataRow(false, "00:46")]
        public void ApplyClock_StoppedClock_DisplaysTimeForTheCorrectPlayer(bool isHost, string expectedTime)
        {
            var control = new MatchClockControl();
            var clock = new MatchClockState
            {
                HostRemainingTime = TimeSpan.FromSeconds(75),
                GuestRemainingTime = TimeSpan.FromSeconds(46),
                GraceRemainingTime = TimeSpan.FromSeconds(3)
            };

            control.ApplyClock(clock, isHost, isLocalTurn: false);

            Assert.AreEqual((expectedTime, "00:03"),
                (control.textBlockGlobalTime.Text, control.textBlockGraceTime.Text));
        }

        [TestMethod]
        public void ApplyClock_FractionalGlobalTimeAndNegativeGrace_RoundsUpAndClampsToZero()
        {
            var control = new MatchClockControl();
            var clock = new MatchClockState
            {
                HostRemainingTime = TimeSpan.FromMilliseconds(60101),
                GraceRemainingTime = TimeSpan.FromMilliseconds(-250)
            };

            control.ApplyClock(clock, isHost: true, isLocalTurn: true);

            Assert.AreEqual(("01:01", "00:00"), (control.textBlockGlobalTime.Text, control.textBlockGraceTime.Text));
        }

        [TestMethod]
        public void ApplyClock_OpponentsTurn_PreservesLocalGlobalTimeWhenGraceEnds()
        {
            var control = new MatchClockControl();
            var clock = new MatchClockState
            {
                HostRemainingTime = TimeSpan.FromSeconds(60),
                GraceRemainingTime = TimeSpan.FromMilliseconds(200),
                IsRunning = true
            };

            control.ApplyClock(clock, isHost: true, isLocalTurn: false);

            try
            {
                DispatcherWait.Until(() => control.textBlockGraceTime.Text == "00:00");
                Assert.AreEqual("01:00", control.textBlockGlobalTime.Text);
            }
            finally
            {
                control.StopDisplay();
            }
        }
    }
}
