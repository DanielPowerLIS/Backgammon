using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public class MatchClockBoundaryTests
    {
        [TestMethod]
        [DataRow(0, 40)]
        [DataRow(9, 31)]
        [DataRow(10, 30)]
        [DataRow(15, 25)]
        public void RemainingTurnTime_GuestTurn_IncludesGrace(int elapsedSeconds, int expectedSeconds)
        {
            TimeSpan timestamp = TimeSpan.Zero;
            var state = CreateState();
            var clock = new MatchClock(state, () => timestamp);
            clock.StartTurn(false);
            timestamp = TimeSpan.FromSeconds(elapsedSeconds);

            TimeSpan remaining = clock.RemainingTurnTime;

            Assert.AreEqual(TimeSpan.FromSeconds(expectedSeconds), remaining);
        }

        [TestMethod]
        [DataRow(39, false)]
        [DataRow(40, true)]
        [DataRow(41, true)]
        public void HasExpired_GuestDeadline_UsesExactBoundary(int elapsedSeconds, bool expected)
        {
            TimeSpan timestamp = TimeSpan.Zero;
            var state = CreateState();
            var clock = new MatchClock(state, () => timestamp);
            clock.StartTurn(false);
            timestamp = TimeSpan.FromSeconds(elapsedSeconds);

            bool expired = clock.HasExpired;

            Assert.AreEqual(expected, expired);
        }

        [TestMethod]
        [DataRow(0, 30)]
        [DataRow(10, 30)]
        [DataRow(20, 20)]
        public void Stop_GuestTurn_ChargesTimeAfterGrace(int elapsedSeconds, int expectedSeconds)
        {
            TimeSpan timestamp = TimeSpan.Zero;
            var state = CreateState();
            var clock = new MatchClock(state, () => timestamp);
            clock.StartTurn(false);
            timestamp = TimeSpan.FromSeconds(elapsedSeconds);

            clock.Stop();

            Assert.AreEqual(TimeSpan.FromSeconds(expectedSeconds), state.GuestRemainingTime);
        }

        private static MatchClockState CreateState()
        {
            return new MatchClockState
            {
                HostRemainingTime = TimeSpan.FromSeconds(20),
                GuestRemainingTime = TimeSpan.FromSeconds(30)
            };
        }
    }
}
