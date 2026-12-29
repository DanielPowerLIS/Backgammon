using System;
using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public sealed class MatchDiceFlowTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public void RollDice_ValuesDiffer_UsesOneMovePerDie()
        {
            MatchState state = ReadyToRoll();
            var values = new Queue<int>(new[] { 3, 5 });

            MatchTurn.RollDice(state, 1, CheckerColor.Blue, values.Dequeue);

            MatchDiceState dice = state.Turn.Dice;
            Assert.AreEqual((3, 5, 1, 1, MatchPhase.MovingCheckers, false),
                (dice.FirstDieValue, dice.SecondDieValue, dice.FirstDieRemainingUses, dice.SecondDieRemainingUses,
                    state.Phase, state.Turn.CanConfirm));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(1)]
        [DataRow(6)]
        public void RollDice_Doubles_GrantsFourUsesAcrossTheTwoDice(int dieValue)
        {
            MatchState state = ReadyToRoll();

            MatchTurn.RollDice(state, 1, CheckerColor.Blue, () => dieValue);

            MatchDiceState dice = state.Turn.Dice;
            Assert.AreEqual((dieValue, dieValue, 2, 2),
                (dice.FirstDieValue, dice.SecondDieValue, dice.FirstDieRemainingUses, dice.SecondDieRemainingUses));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(CheckerColor.Blue)]
        [DataRow(CheckerColor.Pink)]
        public void RollDice_AllEntryPointsBlocked_AllowsPlayerToConfirmWithoutMoving(CheckerColor playerColor)
        {
            MatchState state = ReadyToRoll();
            BlockEntryPoints(state.Board, playerColor);
            var values = new Queue<int>(new[] { 1, 6 });

            MatchTurn.RollDice(state, 1, playerColor, values.Dequeue);

            Assert.AreEqual((MatchPhase.MovingCheckers, 0, true),
                (state.Phase, state.Turn.AvailableMoves.Length, state.Turn.CanConfirm));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void RollDice_PlayerAlreadyRolled_RejectsNewRoll()
        {
            MatchState state = ReadyToRoll();
            state.Phase = MatchPhase.MovingCheckers;

            Assert.ThrowsExactly<ArgumentException>(() => MatchTurn.RollDice(state, 1, CheckerColor.Blue));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(0)]
        [DataRow(1)]
        public void ConfirmTurn_NextPlayerInvalid_DoesNotChangeCurrentTurn(int nextPlayerId)
        {
            MatchState state = ReadyToRoll();
            state.Phase = MatchPhase.MovingCheckers;
            string parameter = null;

            try
            {
                MatchTurn.ConfirmTurn(state, CheckerColor.Blue, nextPlayerId);
            }
            catch (ArgumentException error)
            {
                parameter = error.ParamName;
            }

            Assert.AreEqual(("nextPlayerId", 1, MatchPhase.MovingCheckers),
                (parameter, state.Turn.CurrentPlayerId, state.Phase));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void ConfirmTurn_BeforeRolling_RefusesToSkipTurn()
        {
            MatchState state = ReadyToRoll();

            Assert.ThrowsExactly<ArgumentException>(() => MatchTurn.ConfirmTurn(state, CheckerColor.Blue, 2));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void UndoCheckerMove_SnapshotMissing_RejectsUndo()
        {
            MatchState state = ReadyToRoll();
            state.Phase = MatchPhase.MovingCheckers;

            Assert.ThrowsExactly<ArgumentNullException>(() => MatchTurn.UndoCheckerMove(state, null, CheckerColor.Blue));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void UndoCheckerMove_DuringRollPhase_RejectsStaleSnapshot()
        {
            MatchState state = ReadyToRoll();
            TurnSnapshot snapshot = MatchStateFactory.CreateTurnSnapshot(state);

            Assert.ThrowsExactly<ArgumentException>(() => MatchTurn.UndoCheckerMove(state, snapshot, CheckerColor.Blue));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(ActionKind.Roll)]
        [DataRow(ActionKind.ValidatePlayer)]
        [DataRow(ActionKind.Move)]
        [DataRow(ActionKind.Undo)]
        [DataRow(ActionKind.Confirm)]
        public void TurnOperation_NoMatchState_RejectsOperation(ActionKind kind)
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => RunWithoutState(kind));
        }

        public enum ActionKind
        {
            Roll,
            ValidatePlayer,
            Move,
            Undo,
            Confirm
        }

        private static MatchState ReadyToRoll()
        {
            var state = new MatchState { Phase = MatchPhase.WaitingForRoll };
            state.Turn.CurrentPlayerId = 1;
            state.Board.Points[23].Owner = CheckerColor.Blue;
            state.Board.Points[23].Count = 2;
            return state;
        }

        private static void BlockEntryPoints(MatchBoardState board, CheckerColor playerColor)
        {
            CheckerColor opponent = playerColor == CheckerColor.Blue ? CheckerColor.Pink : CheckerColor.Blue;
            bool blue = playerColor == CheckerColor.Blue;
            board.BlueOnBar = blue ? 1 : 0;
            board.PinkOnBar = blue ? 0 : 1;
            int firstEntryIndex = blue ? 18 : 0;
            for (int index = firstEntryIndex; index < firstEntryIndex + 6; index++)
            {
                board.Points[index].Owner = opponent;
                board.Points[index].Count = 2;
            }
        }

        private static void RunWithoutState(ActionKind kind)
        {
            switch (kind)
            {
                case ActionKind.Roll:
                    MatchTurn.RollDice(null, 1, CheckerColor.Blue);
                    break;
                case ActionKind.ValidatePlayer:
                    MatchTurn.ValidatePlayerTurn(null, 1);
                    break;
                case ActionKind.Move:
                    MatchTurn.MoveChecker(null, CheckerColor.Blue, new CheckerMove());
                    break;
                case ActionKind.Undo:
                    MatchTurn.UndoCheckerMove(null, null, CheckerColor.Blue);
                    break;
                case ActionKind.Confirm:
                    MatchTurn.ConfirmTurn(null, CheckerColor.Blue, 2);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }
}
