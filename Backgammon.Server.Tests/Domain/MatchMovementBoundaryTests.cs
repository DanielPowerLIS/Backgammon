using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public class MatchMovementBoundaryTests
    {
        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        [DataRow(5)]
        [DataRow(6)]
        public void GetAvailableMoves_BlueDie_UsesCorrectDistance(int die)
        {
            MatchBoardState board = CreateBoard(12, CheckerColor.Blue);
            var movement = new MatchMovement(board, CreateDie(die), CheckerColor.Blue);

            CheckerMove move = movement.GetAvailableMoves().Single();

            Assert.AreEqual(12 - die, move.DestinationPointNumber);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        [DataRow(5)]
        [DataRow(6)]
        public void GetAvailableMoves_PinkDie_UsesCorrectDistance(int die)
        {
            MatchBoardState board = CreateBoard(12, CheckerColor.Pink);
            var movement = new MatchMovement(board, CreateDie(die), CheckerColor.Pink);

            CheckerMove move = movement.GetAvailableMoves().Single();

            Assert.AreEqual(12 + die, move.DestinationPointNumber);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        [DataRow(5)]
        [DataRow(6)]
        public void GetAvailableMoves_BlueBar_EntersAtCorrectPoint(int die)
        {
            var board = new MatchBoardState { BlueOnBar = 1 };
            var movement = new MatchMovement(board, CreateDie(die), CheckerColor.Blue);

            CheckerMove move = movement.GetAvailableMoves().Single();

            Assert.AreEqual(25 - die, move.DestinationPointNumber);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        [DataRow(5)]
        [DataRow(6)]
        public void GetAvailableMoves_PinkBar_EntersAtCorrectPoint(int die)
        {
            var board = new MatchBoardState { PinkOnBar = 1 };
            var movement = new MatchMovement(board, CreateDie(die), CheckerColor.Pink);

            CheckerMove move = movement.GetAvailableMoves().Single();

            Assert.AreEqual(die, move.DestinationPointNumber);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        [DataRow(5)]
        [DataRow(6)]
        public void MoveChecker_BlueHit_SendsPinkToBar(int die)
        {
            MatchBoardState board = CreateBoard(12, CheckerColor.Blue);
            SetPoint(board, 12 - die, CheckerColor.Pink, 1);
            var movement = new MatchMovement(board, CreateDie(die), CheckerColor.Blue);
            CheckerMove move = movement.GetAvailableMoves().Single();

            movement.MoveChecker(move);

            Assert.AreEqual(1, board.PinkOnBar);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        [DataRow(5)]
        [DataRow(6)]
        public void MoveChecker_PinkHit_SendsBlueToBar(int die)
        {
            MatchBoardState board = CreateBoard(12, CheckerColor.Pink);
            SetPoint(board, 12 + die, CheckerColor.Blue, 1);
            var movement = new MatchMovement(board, CreateDie(die), CheckerColor.Pink);
            CheckerMove move = movement.GetAvailableMoves().Single();

            movement.MoveChecker(move);

            Assert.AreEqual(1, board.BlueOnBar);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        [DataRow(5)]
        [DataRow(6)]
        public void GetAvailableMoves_BlueBlockedPoint_RejectsMove(int die)
        {
            MatchBoardState board = CreateBoard(12, CheckerColor.Blue);
            SetPoint(board, 12 - die, CheckerColor.Pink, 2);
            var movement = new MatchMovement(board, CreateDie(die), CheckerColor.Blue);

            CheckerMove[] moves = movement.GetAvailableMoves();

            Assert.IsEmpty(moves);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        [DataRow(5)]
        [DataRow(6)]
        public void GetAvailableMoves_PinkBlockedPoint_RejectsMove(int die)
        {
            MatchBoardState board = CreateBoard(12, CheckerColor.Pink);
            SetPoint(board, 12 + die, CheckerColor.Blue, 2);
            var movement = new MatchMovement(board, CreateDie(die), CheckerColor.Pink);

            CheckerMove[] moves = movement.GetAvailableMoves();

            Assert.IsEmpty(moves);
        }

        [TestMethod]
        public void GetAvailableMoves_BluePastFirstPoint_RejectsMove()
        {
            MatchBoardState board = CreateBoard(1, CheckerColor.Blue);
            var movement = new MatchMovement(board, CreateDie(1), CheckerColor.Blue);

            CheckerMove[] moves = movement.GetAvailableMoves();

            Assert.IsEmpty(moves);
        }

        [TestMethod]
        public void GetAvailableMoves_PinkPastLastPoint_RejectsMove()
        {
            MatchBoardState board = CreateBoard(24, CheckerColor.Pink);
            var movement = new MatchMovement(board, CreateDie(1), CheckerColor.Pink);

            CheckerMove[] moves = movement.GetAvailableMoves();

            Assert.IsEmpty(moves);
        }

        private static MatchBoardState CreateBoard(int pointNumber, CheckerColor color)
        {
            var board = new MatchBoardState();
            SetPoint(board, pointNumber, color, 1);
            return board;
        }

        private static void SetPoint(MatchBoardState board, int pointNumber, CheckerColor color, int count)
        {
            MatchPointState point = board.Points[pointNumber - 1];
            point.Owner = color;
            point.Count = count;
        }

        private static MatchDiceState CreateDie(int value)
        {
            return new MatchDiceState
            {
                FirstDieValue = value,
                FirstDieRemainingUses = 1
            };
        }
    }
}
