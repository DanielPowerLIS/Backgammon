using System;
using System.Threading;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Manager;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public sealed class OpeningRollFlowTests : LobbyTestBase
    {
        [TestMethod]
        [TestCategory("Normal")]
        [DataRow(6, 1, true)]
        [DataRow(1, 6, false)]
        public void RollOpeningDie_DifferentValues_StartsTurnForHigherRoll(int hostRoll, int guestRoll, bool hostStarts)
        {
            OpenRollPhase();
            MatchManager.RollOpeningDie(_host, 1, () => hostRoll);

            MatchPreparation preparation = MatchManager.RollOpeningDie(_guest, 1, () => guestRoll);

            int expectedPlayer = hostStarts ? _host.PlayerId : _guest.PlayerId;
            Assert.AreEqual((hostRoll, guestRoll, MatchPhase.WaitingForRoll, MatchPhase.WaitingForRoll, expectedPlayer, true),
                (preparation.OpeningRoll.HostDieValue, preparation.OpeningRoll.GuestDieValue, preparation.Phase,
                    _match.State.Phase, _match.State.Turn.CurrentPlayerId, _match.State.Clock.IsRunning));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void RollOpeningDie_EqualValues_KeepsOpeningPhase()
        {
            OpenRollPhase();
            MatchManager.RollOpeningDie(_host, 1, () => 4);

            MatchPreparation preparation = MatchManager.RollOpeningDie(_guest, 1, () => 4);

            Assert.AreEqual((1, 4, 4, MatchPhase.OpeningRoll, false),
                (preparation.OpeningRoll.RoundNumber, preparation.OpeningRoll.HostDieValue,
                    preparation.OpeningRoll.GuestDieValue, preparation.Phase, _match.State.Clock.IsRunning));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void RollOpeningDie_GuestStartsAfterTie_ResetsBothDice()
        {
            OpenRollPhase();
            MatchManager.RollOpeningDie(_host, 1, () => 3);
            MatchManager.RollOpeningDie(_guest, 1, () => 3);

            MatchOpeningRollState roll = MatchManager.RollOpeningDie(_guest, 2, () => 5).OpeningRoll;

            Assert.AreEqual((2, 0, 5), (roll.RoundNumber, roll.HostDieValue, roll.GuestDieValue));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void RollOpeningDie_GuestAlreadyRolled_RejectsSecondRoll()
        {
            OpenRollPhase();
            MatchManager.RollOpeningDie(_guest, 1, () => 3);

            Assert.ThrowsExactly<ArgumentException>(RollGuestAgain);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void RollOpeningDie_WrongPhase_RejectsRoll()
        {
            Assert.ThrowsExactly<ArgumentException>(RollGuestAgain);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(0)]
        [DataRow(-1)]
        public void RollOpeningDie_InvalidRound_RejectsRoll(int round)
        {
            OpenRollPhase();

            MatchPreparation RollInvalidRound()
            {
                return MatchManager.RollOpeningDie(_guest, round, () => 3);
            }

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(RollInvalidRound);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void RollOpeningDie_TieWithSkippedRound_RejectsRoll()
        {
            OpenRollPhase();
            MatchManager.RollOpeningDie(_host, 1, () => 2);
            MatchManager.RollOpeningDie(_guest, 1, () => 2);

            MatchPreparation SkipRound()
            {
                return MatchManager.RollOpeningDie(_guest, 3, () => 5);
            }

            Assert.ThrowsExactly<ArgumentException>(SkipRound);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void RollOpeningDie_NextRoundBeforeBothRoll_RejectsRoll()
        {
            OpenRollPhase();
            MatchManager.RollOpeningDie(_host, 1, () => 2);

            MatchPreparation RollNextRound()
            {
                return MatchManager.RollOpeningDie(_guest, 2, () => 5);
            }

            Assert.ThrowsExactly<ArgumentException>(RollNextRound);
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void StartCountdown_StartingPhase_RegistersTimer()
        {
            SetCountdownPhase();

            MatchManager.StartCountdown(_host, IgnoreTimer);

            Assert.IsNotNull(_match.CountdownTimer);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void StartCountdown_AlreadyRegistered_KeepsSameTimer()
        {
            SetCountdownPhase();
            MatchManager.StartCountdown(_host, IgnoreTimer);
            Timer timer = _match.CountdownTimer;

            MatchManager.StartCountdown(_guest, IgnoreTimer);

            Assert.AreSame(timer, _match.CountdownTimer);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void StartCountdown_WaitingForPlayers_DoesNotRegisterTimer()
        {
            MatchManager.StartCountdown(_host, IgnoreTimer);

            Assert.IsNull(_match.CountdownTimer);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void CompleteCountdown_AlreadyInOpeningPhase_KeepsVersion()
        {
            OpenRollPhase();
            long version = _match.Preparation.Version;

            MatchPreparation preparation = MatchManager.CompleteCountdown(_match);

            Assert.AreEqual((MatchPhase.OpeningRoll, version), (preparation.Phase, preparation.Version));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void StartCountdown_NullCallback_Throws()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => MatchManager.StartCountdown(_host, null));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void CompleteCountdown_NullMatch_Throws()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => MatchManager.CompleteCountdown(null));
        }

        private ActiveMatch _match;
        private MatchPlayer _host;
        private MatchPlayer _guest;

        [TestInitialize]
        public void CreateMatchInPreparation()
        {
            _match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            MatchSession session = _match.Session;
            _host = new MatchPlayer(session.HostPlayerId, session.RoomId, session.MatchId);
            _guest = new MatchPlayer(session.GuestPlayerId, session.RoomId, session.MatchId);
        }

        private void OpenRollPhase()
        {
            SetCountdownPhase();
            MatchManager.CompleteCountdown(_match);
            _match.StopPreparationTimer();
        }

        private void SetCountdownPhase()
        {
            _match.Preparation.Phase = MatchPhase.StartingCountdown;
            _match.Preparation.CountdownEndsAtUtc = DateTime.UtcNow.AddMinutes(1);
        }

        private MatchPreparation RollGuestAgain()
        {
            return MatchManager.RollOpeningDie(_guest, 1, () => 5);
        }

        private static void IgnoreTimer(object state)
        {
        }
    }
}
