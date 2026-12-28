using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Manager;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public sealed class MatchTurnManagerTests : LobbyTestBase
    {
        private const int SourcePoint = 24;
        private const int DestinationPoint = 23;
        private const int StartingSourceCheckers = 2;
        private const int SingleDieUse = 1;

        private ActiveMatch _match;
        private MatchPlayer _host;
        private MatchPlayer _guest;

        [TestInitialize]
        public void CreateMatchWithHostTurn()
        {
            _match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            MatchSession session = _match.Session;
            _host = new MatchPlayer(session.HostPlayerId, session.RoomId, session.MatchId);
            _guest = new MatchPlayer(session.GuestPlayerId, session.RoomId, session.MatchId);
            _match.State.Phase = MatchPhase.WaitingForRoll;
            _match.State.Turn.CurrentPlayerId = _host.PlayerId;
            _match.Clock.StartTurn(isHostTurn: true);
        }

        // CP-071.
        [TestMethod]
        public void RollDice_CurrentPlayerAndVersion_AdvancesMatchVersionAndPhase()
        {
            long previousVersion = _match.State.Version;

            MatchState state = MatchManager.RollDice(_host, previousVersion);

            Assert.AreEqual((previousVersion + 1, MatchPhase.MovingCheckers), (state.Version, state.Phase));
        }

        // CP-072.
        [TestMethod]
        public void RollDice_OutdatedVersion_ThrowsArgumentException()
        {
            long outdatedVersion = _match.State.Version - 1;

            Assert.Throws<ArgumentException>(() => MatchManager.RollDice(_host, outdatedVersion));
        }

        // CP-073.
        [TestMethod]
        public void RollDice_OpponentsTurn_ThrowsUnauthorizedAccessException()
        {
            long currentVersion = _match.State.Version;

            Assert.Throws<UnauthorizedAccessException>(() => MatchManager.RollDice(_guest, currentVersion));
        }

        // CP-074.
        [TestMethod]
        public void MoveChecker_LegalMove_EnablesUndo()
        {
            CheckerMove move = SetUpSingleDieMove();
            long previousVersion = _match.State.Version;

            MatchState state = MatchManager.MoveChecker(_host, move, previousVersion);

            Assert.AreEqual((previousVersion + 1, true), (state.Version, state.Turn.CanUndo));
        }

        // CP-075.
        [TestMethod]
        public void UndoCheckerMove_OneMoveInHistory_RestoresBoardAndDie()
        {
            CheckerMove move = SetUpSingleDieMove();
            MatchState movedState = MatchManager.MoveChecker(_host, move, _match.State.Version);

            MatchState state = MatchManager.UndoCheckerMove(_host, movedState.Version);

            Assert.AreEqual((StartingSourceCheckers, SingleDieUse, false),
                (state.Board.Points[SourcePoint - 1].Count, state.Turn.Dice.FirstDieRemainingUses, state.Turn.CanUndo));
        }

        // CP-076.
        [TestMethod]
        public void UndoCheckerMove_NoMoveInHistory_ThrowsArgumentException()
        {
            SetUpSingleDieMove();
            long currentVersion = _match.State.Version;

            Assert.Throws<ArgumentException>(() => MatchManager.UndoCheckerMove(_host, currentVersion));
        }

        // CP-077.
        [TestMethod]
        public void ConfirmTurn_LegalMoveStillAvailable_ThrowsArgumentException()
        {
            SetUpSingleDieMove();
            long currentVersion = _match.State.Version;

            Assert.Throws<ArgumentException>(() => MatchManager.ConfirmTurn(_host, currentVersion));
        }

        // CP-078.
        [TestMethod]
        public void ConfirmTurn_AllDiceUsed_StartsOpponentsTurn()
        {
            CheckerMove move = SetUpSingleDieMove();
            MatchState movedState = MatchManager.MoveChecker(_host, move, _match.State.Version);

            MatchState state = MatchManager.ConfirmTurn(_host, movedState.Version);

            Assert.AreEqual((_guest.PlayerId, MatchPhase.WaitingForRoll, true),
                (state.Turn.CurrentPlayerId, state.Phase, state.Clock.IsRunning));
        }

        // CP-079.
        [TestMethod]
        public void GetMatchState_PlayerOutsideMatch_ThrowsUnauthorizedAccessException()
        {
            int outsiderId = TestRoom.CreatePlayer().Session.PlayerId;
            string roomId = _match.Session.RoomId;
            string matchId = _match.Session.MatchId;

            Assert.Throws<UnauthorizedAccessException>(() => MatchManager.GetMatchState(outsiderId, roomId, matchId));
        }

        // CP-080.
        [TestMethod]
        public void GetMatchState_ReturnedBoardEdited_KeepsOriginalBoard()
        {
            MatchState snapshot = MatchManager.GetMatchState(_host.PlayerId, _host.RoomId, _host.MatchId);
            snapshot.Board.Points[SourcePoint - 1].Count = 0;

            MatchState state = MatchManager.GetMatchState(_host.PlayerId, _host.RoomId, _host.MatchId);

            Assert.AreEqual(StartingSourceCheckers, state.Board.Points[SourcePoint - 1].Count);
        }

        // CP-090.
        [TestMethod]
        public void MoveChecker_LastCheckerBorneOff_FinishesMatchWithHostAsWinner()
        {
            const int blueFinalPoint = 1;
            const int checkersAlreadyBorneOff = 14;
            var board = new MatchBoardState { BlueBorneOff = checkersAlreadyBorneOff };
            board.Points[blueFinalPoint - 1].Owner = CheckerColor.Blue;
            board.Points[blueFinalPoint - 1].Count = 1;
            _match.State.Board = board;
            _match.State.Phase = MatchPhase.MovingCheckers;
            _match.State.Turn.Dice.FirstDieValue = 1;
            _match.State.Turn.Dice.FirstDieRemainingUses = SingleDieUse;
            var move = new CheckerMove
            {
                SourcePointNumber = blueFinalPoint,
                DestinationPointNumber = MatchBearingOff.BorneOffDestinationPointNumber,
                FirstDieUses = SingleDieUse
            };
            long version = _match.State.Version;

            MatchState state = MatchManager.MoveChecker(_host, move, version);

            Assert.AreEqual((MatchPhase.Finished, _host.PlayerId, MatchEndReason.AllCheckersBorneOff),
                (state.Phase, state.Result.WinnerPlayerId, state.Result.Reason));
        }

        private CheckerMove SetUpSingleDieMove()
        {
            _match.State.Phase = MatchPhase.MovingCheckers;
            _match.State.Turn.Dice.FirstDieValue = 1;
            _match.State.Turn.Dice.FirstDieRemainingUses = SingleDieUse;

            return new CheckerMove
            {
                SourcePointNumber = SourcePoint,
                DestinationPointNumber = DestinationPoint,
                FirstDieUses = SingleDieUse
            };
        }
    }
}
