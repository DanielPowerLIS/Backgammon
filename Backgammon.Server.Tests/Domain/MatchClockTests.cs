using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public class MatchClockTests
    {
        [TestMethod]
        public void Constructor_Null_ThrowsArgumentNull()
        {
            Assert.Throws<ArgumentNullException>(() => new MatchClock(null));
        }

        [TestMethod]
        public void RemainingTurnTime_Stopped_ReturnsZero()
        {
            var state = new MatchClockState();
            var clock = new MatchClock(state);

            TimeSpan remaining = clock.RemainingTurnTime;

            Assert.AreEqual(TimeSpan.Zero, remaining);
        }

        [TestMethod]
        public void HasExpired_Stopped_ReturnsFalse()
        {
            var state = new MatchClockState();
            var clock = new MatchClock(state);

            bool expired = clock.HasExpired;

            Assert.IsFalse(expired);
        }

        [TestMethod]
        public void StartTurn_Host_StartsClock()
        {
            var state = new MatchClockState();
            var clock = new MatchClock(state);

            clock.StartTurn(true);

            Assert.IsTrue(state.IsRunning);
        }

        [TestMethod]
        public void StartTurn_Guest_StartsClock()
        {
            var state = new MatchClockState();
            var clock = new MatchClock(state);

            clock.StartTurn(false);

            Assert.IsTrue(state.IsRunning);
        }

        [TestMethod]
        public void StartTurn_HostWithoutTime_ThrowsArgumentException()
        {
            var state = new MatchClockState
            {
                HostRemainingTime = TimeSpan.Zero
            };
            var clock = new MatchClock(state);

            Assert.Throws<ArgumentException>(() => clock.StartTurn(true));
        }

        [TestMethod]
        public void StartTurn_GuestWithoutTime_ThrowsArgumentException()
        {
            var state = new MatchClockState
            {
                GuestRemainingTime = TimeSpan.Zero
            };
            var clock = new MatchClock(state);

            Assert.Throws<ArgumentException>(() => clock.StartTurn(false));
        }

        [TestMethod]
        public void StartTurn_AlreadyRunning_ThrowsInvalidOperation()
        {
            var state = new MatchClockState();
            var clock = new MatchClock(state);
            clock.StartTurn(true);

            Assert.Throws<InvalidOperationException>(() => clock.StartTurn(false));
        }

        [TestMethod]
        public void Stop_Running_StopsClock()
        {
            var state = new MatchClockState();
            var clock = new MatchClock(state);
            clock.StartTurn(true);

            clock.Stop();

            Assert.IsFalse(state.IsRunning);
        }

        [TestMethod]
        public void Stop_Running_ClearsGrace()
        {
            var state = new MatchClockState();
            var clock = new MatchClock(state);
            clock.StartTurn(true);

            clock.Stop();

            Assert.AreEqual(TimeSpan.Zero, state.GraceRemainingTime);
        }
    }
}
