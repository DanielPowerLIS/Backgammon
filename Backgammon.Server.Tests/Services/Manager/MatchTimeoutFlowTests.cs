using System;
using System.Collections.Generic;
using System.Threading;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public sealed class MatchTimeoutFlowTests : LobbyTestBase
    {
        [TestMethod]
        [TestCategory("Normal")]
        [DataRow(true)]
        [DataRow(false)]
        public void CompleteTimeout_TurnExpires_RecordsOpponentAsWinner(bool hostTurn)
        {
            StartTurn(hostTurn);
            _now = TimeSpan.FromSeconds(12);
            int winner = hostTurn ? _guest.PlayerId : _host.PlayerId;
            int loser = hostTurn ? _host.PlayerId : _guest.PlayerId;

            MatchState state = MatchManager.CompleteTimeout(_match);

            Assert.AreEqual((MatchPhase.Finished, winner, loser, MatchEndReason.TimeExpired, false),
                (state.Phase, state.Result.WinnerPlayerId, state.Result.LoserPlayerId, state.Result.Reason,
                    state.Clock.IsRunning));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void CompleteTimeout_GraceStillAvailable_LeavesTurnRunning()
        {
            StartTurn(hostTurn: true);
            _now = TimeSpan.FromSeconds(8);
            long version = _match.State.Version;

            MatchState state = MatchManager.CompleteTimeout(_match);

            Assert.AreEqual((MatchPhase.WaitingForRoll, _host.PlayerId, version, true),
                (state.Phase, state.Turn.CurrentPlayerId, state.Version, state.Clock.IsRunning));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void CompleteTimeout_AlreadyFinished_ReturnsSameResultAndVersion()
        {
            StartTurn(hostTurn: true);
            _now = TimeSpan.FromSeconds(12);
            MatchState finished = MatchManager.CompleteTimeout(_match);

            MatchState repeated = MatchManager.CompleteTimeout(_match);

            Assert.AreEqual((finished.Version, _guest.PlayerId, MatchEndReason.TimeExpired),
                (repeated.Version, repeated.Result.WinnerPlayerId, repeated.Result.Reason));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void GameServiceGetMatchState_ExpiryDiscoveredWhileReading_ReturnsFinishedResult()
        {
            StartTurn(hostTurn: true);
            _now = TimeSpan.FromSeconds(12);
            var service = new GameService();

            MatchState state = service.GetMatchState(TestRoom.Guest.Session.SessionId, _guest.RoomId, _guest.MatchId);

            Assert.AreEqual((MatchPhase.Finished, _guest.PlayerId, MatchEndReason.TimeExpired),
                (state.Phase, state.Result.WinnerPlayerId, state.Result.Reason));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(PlayerAction.Roll)]
        [DataRow(PlayerAction.Move)]
        [DataRow(PlayerAction.Undo)]
        [DataRow(PlayerAction.Confirm)]
        public void TurnAction_TimeExpiresBeforeRequest_ReturnsFinishedState(PlayerAction action)
        {
            StartTurn(hostTurn: true);
            _now = TimeSpan.FromSeconds(12);
            long staleVersion = _match.State.Version - 1;

            MatchState state = PerformAction(action, staleVersion);

            Assert.AreEqual((MatchPhase.Finished, _guest.PlayerId, MatchEndReason.TimeExpired),
                (state.Phase, state.Result.WinnerPlayerId, state.Result.Reason));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(PlayerAction.Roll)]
        [DataRow(PlayerAction.Move)]
        [DataRow(PlayerAction.Undo)]
        [DataRow(PlayerAction.Confirm)]
        public void TurnAction_StaleVersionBeforeDeadline_RejectsRequest(PlayerAction action)
        {
            StartTurn(hostTurn: true);
            long staleVersion = _match.State.Version - 1;

            Assert.ThrowsExactly<ArgumentException>(() => PerformAction(action, staleVersion));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void CompleteTimeout_NullMatch_Throws()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => MatchManager.CompleteTimeout(null));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void CompleteTimeout_RemovedMatch_Throws()
        {
            MatchManager.RemoveMatch(_host.RoomId);

            Assert.ThrowsExactly<KeyNotFoundException>(() => MatchManager.CompleteTimeout(_match));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void CompleteTimeout_PreviousMatchInstance_Throws()
        {
            _match.State.Phase = MatchPhase.Finished;
            MatchManager.CreateMatch(_host.PlayerId, _host.RoomId);

            Assert.ThrowsExactly<KeyNotFoundException>(() => MatchManager.CompleteTimeout(_match));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void StartTurnTimer_ClockRunning_RegistersTimer()
        {
            StartTurn(hostTurn: true);

            MatchManager.StartTurnTimer(_host, IgnoreTimer);

            Assert.IsNotNull(_match.TurnTimer);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void StartTurnTimer_ExistingTimer_ReusesTimer()
        {
            StartTurn(hostTurn: true);
            MatchManager.StartTurnTimer(_host, IgnoreTimer);
            Timer timer = _match.TurnTimer;

            MatchManager.StartTurnTimer(_host, IgnoreTimer);

            Assert.AreSame(timer, _match.TurnTimer);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void StartTurnTimer_ClockStopped_DoesNotRegisterTimer()
        {
            MatchManager.StartTurnTimer(_host, IgnoreTimer);

            Assert.IsNull(_match.TurnTimer);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void StartTurnTimer_NullCallback_Throws()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => MatchManager.StartTurnTimer(_host, null));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void ConfirmTurn_TimeExpiresDuringConfirmation_AwardsOpponentAndKeepsPreviousTurn()
        {
            StartTurn(hostTurn: true);
            _match.State.Phase = MatchPhase.MovingCheckers;
            ExpireAfterNextClockRead();

            MatchState state = MatchManager.ConfirmTurn(_host, _match.State.Version);

            Assert.AreEqual((MatchPhase.Finished, MatchEndReason.TimeExpired, _guest.PlayerId, _host.PlayerId),
                (state.Phase, state.Result.Reason, state.Result.WinnerPlayerId, state.Turn.CurrentPlayerId));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void MoveChecker_TimeExpiresWhileRemovingLastChecker_AwardsOpponentOnTime()
        {
            StartTurn(hostTurn: true);
            _match.State.Phase = MatchPhase.MovingCheckers;
            _match.State.Board = new MatchBoardState { BlueBorneOff = 14 };
            _match.State.Board.Points[0].Owner = CheckerColor.Blue;
            _match.State.Board.Points[0].Count = 1;
            _match.State.Turn.Dice.FirstDieValue = 1;
            _match.State.Turn.Dice.FirstDieRemainingUses = 1;
            var move = new CheckerMove
            {
                SourcePointNumber = 1,
                DestinationPointNumber = MatchBearingOff.BorneOffDestinationPointNumber,
                FirstDieUses = 1
            };
            ExpireAfterNextClockRead();

            MatchState state = MatchManager.MoveChecker(_host, move, _match.State.Version);

            Assert.AreEqual((15, MatchPhase.Finished, MatchEndReason.TimeExpired, _guest.PlayerId),
                (state.Board.BlueBorneOff, state.Phase, state.Result.Reason, state.Result.WinnerPlayerId));
        }

        private ActiveMatch _match;
        private MatchPlayer _host;
        private MatchPlayer _guest;
        private TimeSpan _now;
        private readonly Queue<TimeSpan> _clockReads = new Queue<TimeSpan>();

        public enum PlayerAction
        {
            Roll,
            Move,
            Undo,
            Confirm
        }

        [TestInitialize]
        public void CreateTimedMatch()
        {
            TestRoom.JoinGuest();
            MatchSession session = MatchManager.CreateMatch(
                TestRoom.Host.Session.PlayerId, TestRoom.RoomId, CreateMatch);
            _match.StopPreparationTimer();
            _host = new MatchPlayer(session.HostPlayerId, session.RoomId, session.MatchId);
            _guest = new MatchPlayer(session.GuestPlayerId, session.RoomId, session.MatchId);
        }

        private ActiveMatch CreateMatch(MatchSession session)
        {
            _match = new ActiveMatch(session, CreateClock);
            return _match;
        }

        private MatchClock CreateClock(MatchClockState state)
        {
            return new MatchClock(state, ReadTime);
        }

        private TimeSpan ReadTime()
        {
            if (_clockReads.Count > 0)
            {
                _now = _clockReads.Dequeue();
            }

            return _now;
        }

        private void ExpireAfterNextClockRead()
        {
            _clockReads.Enqueue(TimeSpan.FromSeconds(11));
            _clockReads.Enqueue(TimeSpan.FromSeconds(12));
        }

        private void StartTurn(bool hostTurn)
        {
            _match.State.Phase = MatchPhase.WaitingForRoll;
            _match.State.Turn.CurrentPlayerId = hostTurn ? _host.PlayerId : _guest.PlayerId;
            _match.State.Clock.HostRemainingTime = TimeSpan.FromSeconds(2);
            _match.State.Clock.GuestRemainingTime = TimeSpan.FromSeconds(2);
            _match.Clock.StartTurn(hostTurn);
        }

        private MatchState PerformAction(PlayerAction action, long version)
        {
            switch (action)
            {
                case PlayerAction.Roll:
                    return MatchManager.RollDice(_host, version);
                case PlayerAction.Move:
                    return MatchManager.MoveChecker(_host, new CheckerMove(), version);
                case PlayerAction.Undo:
                    return MatchManager.UndoCheckerMove(_host, version);
                case PlayerAction.Confirm:
                    return MatchManager.ConfirmTurn(_host, version);
                default:
                    throw new ArgumentOutOfRangeException(nameof(action));
            }
        }

        private static void IgnoreTimer(object state)
        {
        }
    }
}
