using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public class MatchTurnTests
    {
        [TestMethod]
        public void ValidatePlayerTurn_OtherPlayer_ThrowsUnauthorized()
        {
            MatchState state = CreateMovingState();

            Assert.Throws<UnauthorizedAccessException>(
                () => MatchTurn.ValidatePlayerTurn(state, 2));
        }

        [TestMethod]
        public void MoveChecker_WrongPhase_ThrowsArgumentException()
        {
            MatchState state = CreateMovingState();
            state.Phase = MatchPhase.WaitingForRoll;
            CheckerMove move = CreateMove();

            Assert.Throws<ArgumentException>(
                () => MatchTurn.MoveChecker(state, CheckerColor.Blue, move));
        }

        [TestMethod]
        public void MoveChecker_Capture_AddsToPot()
        {
            MatchState state = CreateMovingState();
            state.SharedPot = 5;
            state.Board.Points[5].Owner = CheckerColor.Pink;
            state.Board.Points[5].Count = 1;
            CheckerMove move = CreateMove();

            MatchTurn.MoveChecker(state, CheckerColor.Blue, move);

            Assert.AreEqual(15, state.SharedPot);
        }

        [TestMethod]
        public void MoveChecker_Capture_IncrementsCount()
        {
            MatchState state = CreateMovingState();
            state.CaptureNumber = 2;
            state.Board.Points[5].Owner = CheckerColor.Pink;
            state.Board.Points[5].Count = 1;
            CheckerMove move = CreateMove();

            MatchTurn.MoveChecker(state, CheckerColor.Blue, move);

            Assert.AreEqual(3L, state.CaptureNumber);
        }

        [TestMethod]
        public void MoveChecker_LastMove_AllowsConfirm()
        {
            MatchState state = CreateMovingState();
            CheckerMove move = CreateMove();

            MatchTurn.MoveChecker(state, CheckerColor.Blue, move);

            Assert.IsTrue(state.Turn.CanConfirm);
        }

        [TestMethod]
        public void UndoCheckerMove_AfterMove_RestoresBoard()
        {
            MatchState state = CreateMovingState();
            TurnSnapshot snapshot = MatchStateFactory.CreateTurnSnapshot(state);
            MatchTurn.MoveChecker(state, CheckerColor.Blue, CreateMove());

            MatchTurn.UndoCheckerMove(state, snapshot, CheckerColor.Blue);

            Assert.AreEqual(1, state.Board.Points[7].Count);
        }

        [TestMethod]
        public void UndoCheckerMove_AfterMove_RestoresDie()
        {
            MatchState state = CreateMovingState();
            TurnSnapshot snapshot = MatchStateFactory.CreateTurnSnapshot(state);
            MatchTurn.MoveChecker(state, CheckerColor.Blue, CreateMove());

            MatchTurn.UndoCheckerMove(state, snapshot, CheckerColor.Blue);

            Assert.AreEqual(1, state.Turn.Dice.FirstDieRemainingUses);
        }

        [TestMethod]
        public void ConfirmTurn_MovesRemain_ThrowsArgumentException()
        {
            MatchState state = CreateMovingState();

            Assert.Throws<ArgumentException>(
                () => MatchTurn.ConfirmTurn(state, CheckerColor.Blue, 2));
        }

        [TestMethod]
        public void ConfirmTurn_NoMoves_ChangesPlayer()
        {
            MatchState state = CreateMovingState();
            state.Turn.Dice.FirstDieRemainingUses = 0;

            MatchTurn.ConfirmTurn(state, CheckerColor.Blue, 2);

            Assert.AreEqual(2, state.Turn.CurrentPlayerId);
        }

        [TestMethod]
        public void ConfirmTurn_NoMoves_WaitsForRoll()
        {
            MatchState state = CreateMovingState();
            state.Turn.Dice.FirstDieRemainingUses = 0;

            MatchTurn.ConfirmTurn(state, CheckerColor.Blue, 2);

            Assert.AreEqual(MatchPhase.WaitingForRoll, state.Phase);
        }

        private static MatchState CreateMovingState()
        {
            var state = new MatchState
            {
                Phase = MatchPhase.MovingCheckers
            };

            state.Board.Points[7].Owner = CheckerColor.Blue;
            state.Board.Points[7].Count = 1;
            state.Turn.CurrentPlayerId = 1;
            state.Turn.Dice.FirstDieValue = 2;
            state.Turn.Dice.FirstDieRemainingUses = 1;

            return state;
        }

        private static CheckerMove CreateMove()
        {
            var move = new CheckerMove
            {
                SourcePointNumber = 8,
                DestinationPointNumber = 6,
                FirstDieUses = 1
            };

            return move;
        }
    }
}
