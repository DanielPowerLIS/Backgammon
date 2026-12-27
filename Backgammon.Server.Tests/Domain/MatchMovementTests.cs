using System;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public class MatchMovementTests
    {
        [TestMethod]
        public void GetAvailableMoves_BlueOpen_MovesBackward()
        {
            MatchBoardState board = CreateBlueBoard();
            MatchDiceState dice = CreateSingleDie(2);
            var movement = new MatchMovement(board, dice, CheckerColor.Blue);

            CheckerMove[] moves = movement.GetAvailableMoves();

            Assert.AreEqual(6, moves.Single().DestinationPointNumber);
        }

        [TestMethod]
        public void GetAvailableMoves_PinkOpen_MovesForward()
        {
            var board = new MatchBoardState();
            board.Points[0].Owner = CheckerColor.Pink;
            board.Points[0].Count = 1;
            MatchDiceState dice = CreateSingleDie(2);
            var movement = new MatchMovement(board, dice, CheckerColor.Pink);

            CheckerMove[] moves = movement.GetAvailableMoves();

            Assert.AreEqual(3, moves.Single().DestinationPointNumber);
        }

        [TestMethod]
        public void GetAvailableMoves_Blocked_ReturnsEmpty()
        {
            MatchBoardState board = CreateBlueBoard();
            board.Points[5].Owner = CheckerColor.Pink;
            board.Points[5].Count = 2;
            MatchDiceState dice = CreateSingleDie(2);
            var movement = new MatchMovement(board, dice, CheckerColor.Blue);

            CheckerMove[] moves = movement.GetAvailableMoves();

            Assert.HasCount(0, moves);
        }

        [TestMethod]
        public void MoveChecker_EnemySingle_Captures()
        {
            MatchBoardState board = CreateBlueBoard();
            board.Points[5].Owner = CheckerColor.Pink;
            board.Points[5].Count = 1;
            MatchDiceState dice = CreateSingleDie(2);
            CheckerMove move = CreateMove(8, 6);
            var movement = new MatchMovement(board, dice, CheckerColor.Blue);

            bool captured = movement.MoveChecker(move);

            Assert.IsTrue(captured);
        }

        [TestMethod]
        public void MoveChecker_EnemySingle_AddsToBar()
        {
            MatchBoardState board = CreateBlueBoard();
            board.Points[5].Owner = CheckerColor.Pink;
            board.Points[5].Count = 1;
            MatchDiceState dice = CreateSingleDie(2);
            CheckerMove move = CreateMove(8, 6);
            var movement = new MatchMovement(board, dice, CheckerColor.Blue);

            movement.MoveChecker(move);

            Assert.AreEqual(1, board.PinkOnBar);
        }

        [TestMethod]
        public void MoveChecker_FriendlyPoint_Stacks()
        {
            MatchBoardState board = CreateBlueBoard();
            board.Points[5].Owner = CheckerColor.Blue;
            board.Points[5].Count = 2;
            MatchDiceState dice = CreateSingleDie(2);
            CheckerMove move = CreateMove(8, 6);
            var movement = new MatchMovement(board, dice, CheckerColor.Blue);

            movement.MoveChecker(move);

            Assert.AreEqual(3, board.Points[5].Count);
        }

        [TestMethod]
        public void GetAvailableMoves_BlueOnBar_UsesBar()
        {
            var board = new MatchBoardState();
            board.BlueOnBar = 1;
            board.Points[7].Owner = CheckerColor.Blue;
            board.Points[7].Count = 1;
            MatchDiceState dice = CreateSingleDie(1);
            var movement = new MatchMovement(board, dice, CheckerColor.Blue);

            CheckerMove[] moves = movement.GetAvailableMoves();

            Assert.AreEqual(25, moves.Single().SourcePointNumber);
        }

        [TestMethod]
        public void MoveChecker_BlueOnBar_ClearsBar()
        {
            var board = new MatchBoardState();
            board.BlueOnBar = 1;
            MatchDiceState dice = CreateSingleDie(1);
            CheckerMove move = CreateMove(25, 24);
            var movement = new MatchMovement(board, dice, CheckerColor.Blue);

            movement.MoveChecker(move);

            Assert.AreEqual(0, board.BlueOnBar);
        }

        [TestMethod]
        public void GetAvailableMove_Invalid_ThrowsArgumentException()
        {
            MatchBoardState board = CreateBlueBoard();
            MatchDiceState dice = CreateSingleDie(2);
            CheckerMove move = CreateMove(8, 5);
            var movement = new MatchMovement(board, dice, CheckerColor.Blue);

            Assert.Throws<ArgumentException>(() => movement.GetAvailableMove(move));
        }

        [TestMethod]
        public void GetAvailableMoves_BarBlocked_ReturnsEmpty()
        {
            var board = new MatchBoardState();
            board.BlueOnBar = 1;
            board.Points[23].Owner = CheckerColor.Pink;
            board.Points[23].Count = 2;
            board.Points[22].Owner = CheckerColor.Pink;
            board.Points[22].Count = 2;
            var dice = new MatchDiceState
            {
                FirstDieValue = 1,
                SecondDieValue = 2,
                FirstDieRemainingUses = 1,
                SecondDieRemainingUses = 1
            };
            var movement = new MatchMovement(board, dice, CheckerColor.Blue);

            CheckerMove[] moves = movement.GetAvailableMoves();

            Assert.HasCount(0, moves);
        }

        private static MatchBoardState CreateBlueBoard()
        {
            var board = new MatchBoardState();
            board.Points[7].Owner = CheckerColor.Blue;
            board.Points[7].Count = 1;

            return board;
        }

        private static MatchDiceState CreateSingleDie(int value)
        {
            var dice = new MatchDiceState
            {
                FirstDieValue = value,
                FirstDieRemainingUses = 1
            };

            return dice;
        }

        private static CheckerMove CreateMove(int source, int destination)
        {
            var move = new CheckerMove
            {
                SourcePointNumber = source,
                DestinationPointNumber = destination,
                FirstDieUses = 1
            };

            return move;
        }
    }
}
