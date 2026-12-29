using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public sealed class MatchClockFlowTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        [DataRow(true, 13, 17, 30)]
        [DataRow(false, 16, 20, 24)]
        public void UpdateState_ElapsedBeyondGrace_ChargesOnlyActivePlayer(
            bool hostTurn, int elapsedSeconds, int expectedHostSeconds, int expectedGuestSeconds)
        {
            TimeSpan timestamp = TimeSpan.FromMinutes(30);
            var state = CreateClockState();
            var clock = new MatchClock(state, () => timestamp);
            clock.StartTurn(hostTurn);
            timestamp += TimeSpan.FromSeconds(elapsedSeconds);

            clock.UpdateState();

            Assert.AreEqual((TimeSpan.FromSeconds(expectedHostSeconds), TimeSpan.FromSeconds(expectedGuestSeconds),
                TimeSpan.Zero), (state.HostRemainingTime, state.GuestRemainingTime, state.GraceRemainingTime));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(0, 10)]
        [DataRow(6, 4)]
        [DataRow(10, 0)]
        public void UpdateState_WithinGrace_LeavesGlobalTimeUntouched(int elapsedSeconds, int expectedGrace)
        {
            TimeSpan timestamp = TimeSpan.Zero;
            var state = CreateClockState();
            var clock = new MatchClock(state, () => timestamp);
            clock.StartTurn(isHostTurn: true);
            timestamp = TimeSpan.FromSeconds(elapsedSeconds);

            clock.UpdateState();

            Assert.AreEqual((TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(expectedGrace)),
                (state.HostRemainingTime, state.GraceRemainingTime));
        }

        [TestMethod]
        [TestCategory("Normal")]
        [DataRow(29, false, 1)]
        [DataRow(30, true, 0)]
        [DataRow(65, true, 0)]
        public void Stop_AroundDeadline_ReportsExpirationAndRemainingTime(
            int elapsedSeconds, bool expectedExpiration, int expectedRemainingSeconds)
        {
            TimeSpan timestamp = TimeSpan.Zero;
            var state = CreateClockState();
            var clock = new MatchClock(state, () => timestamp);
            clock.StartTurn(isHostTurn: true);
            timestamp = TimeSpan.FromSeconds(elapsedSeconds);

            bool expired = clock.Stop();

            Assert.AreEqual((expectedExpiration, TimeSpan.FromSeconds(expectedRemainingSeconds), false, TimeSpan.Zero),
                (expired, state.HostRemainingTime, state.IsRunning, state.GraceRemainingTime));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void StartTurn_AfterHostStops_GivesGuestFreshGrace()
        {
            TimeSpan timestamp = TimeSpan.Zero;
            var state = CreateClockState();
            var clock = new MatchClock(state, () => timestamp);
            clock.StartTurn(isHostTurn: true);
            timestamp = TimeSpan.FromSeconds(15);
            clock.Stop();

            clock.StartTurn(isHostTurn: false);

            Assert.AreEqual((TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(10)),
                (state.HostRemainingTime, state.GuestRemainingTime, state.GraceRemainingTime));
        }

        private static MatchClockState CreateClockState()
        {
            return new MatchClockState
            {
                HostRemainingTime = TimeSpan.FromSeconds(20),
                GuestRemainingTime = TimeSpan.FromSeconds(30)
            };
        }
    }
}
