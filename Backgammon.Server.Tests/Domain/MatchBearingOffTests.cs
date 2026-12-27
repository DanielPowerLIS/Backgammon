using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public class MatchBearingOffTests
    {
        [TestMethod]
        public void CanBearOff_BlueReady_ReturnsTrue()
        {
            MatchBoardState board = CreateBlueBoard();
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            bool canBearOff = bearingOff.CanBearOff();

            Assert.IsTrue(canBearOff);
        }

        [TestMethod]
        public void CanBearOff_PinkReady_ReturnsTrue()
        {
            var board = new MatchBoardState();
            board.Points[23].Owner = CheckerColor.Pink;
            board.Points[23].Count = 15;
            var bearingOff = new MatchBearingOff(board, CheckerColor.Pink);

            bool canBearOff = bearingOff.CanBearOff();

            Assert.IsTrue(canBearOff);
        }

        [TestMethod]
        public void CanBearOff_BlueOnBar_ReturnsFalse()
        {
            MatchBoardState board = CreateBlueBoard();
            board.Points[0].Count = 14;
            board.BlueOnBar = 1;
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            bool canBearOff = bearingOff.CanBearOff();

            Assert.IsFalse(canBearOff);
        }

        [TestMethod]
        public void CanBearOff_BlueOutside_ReturnsFalse()
        {
            MatchBoardState board = CreateBlueBoard();
            board.Points[0].Count = 14;
            board.Points[1].Owner = CheckerColor.Blue;
            board.Points[1].Count = 1;
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            bool canBearOff = bearingOff.CanBearOff();

            Assert.IsFalse(canBearOff);
        }

        [TestMethod]
        public void GetAvailableMoves_BothDice_ReturnsTwo()
        {
            MatchBoardState board = CreateBlueBoard();
            MatchDiceState dice = CreateDice(1, 1);
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            CheckerMove[] moves = bearingOff.GetAvailableMoves(dice);

            Assert.HasCount(2, moves);
        }

        [TestMethod]
        public void GetAvailableMoves_BlueReady_StartsAtOne()
        {
            MatchBoardState board = CreateBlueBoard();
            MatchDiceState dice = CreateDice(1, 1);
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            CheckerMove[] moves = bearingOff.GetAvailableMoves(dice);

            Assert.AreEqual(1, moves[0].SourcePointNumber);
        }

        [TestMethod]
        public void GetAvailableMoves_BlueReady_EndsOffBoard()
        {
            MatchBoardState board = CreateBlueBoard();
            MatchDiceState dice = CreateDice(1, 1);
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            CheckerMove[] moves = bearingOff.GetAvailableMoves(dice);

            Assert.AreEqual(
                MatchBearingOff.BorneOffDestinationPointNumber,
                moves[0].DestinationPointNumber);
        }

        [TestMethod]
        public void GetAvailableMoves_BothDice_UsesFirstDie()
        {
            MatchBoardState board = CreateBlueBoard();
            MatchDiceState dice = CreateDice(1, 1);
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            CheckerMove[] moves = bearingOff.GetAvailableMoves(dice);

            Assert.AreEqual(1, moves[0].FirstDieUses);
        }

        [TestMethod]
        public void GetAvailableMoves_BothDice_UsesSecondDie()
        {
            MatchBoardState board = CreateBlueBoard();
            MatchDiceState dice = CreateDice(1, 1);
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            CheckerMove[] moves = bearingOff.GetAvailableMoves(dice);

            Assert.AreEqual(1, moves[1].SecondDieUses);
        }

        [TestMethod]
        public void GetAvailableMoves_SecondDie_ReturnsOne()
        {
            MatchBoardState board = CreateBlueBoard();
            MatchDiceState dice = CreateDice(0, 1);
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            CheckerMove[] moves = bearingOff.GetAvailableMoves(dice);

            Assert.HasCount(1, moves);
        }

        [TestMethod]
        public void GetAvailableMoves_SecondDie_UsesSecondDie()
        {
            MatchBoardState board = CreateBlueBoard();
            MatchDiceState dice = CreateDice(0, 1);
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            CheckerMove[] moves = bearingOff.GetAvailableMoves(dice);

            Assert.AreEqual(1, moves[0].SecondDieUses);
        }

        [TestMethod]
        public void RemoveChecker_LastBlue_EmptiesPoint()
        {
            MatchBoardState board = CreateLastBlueBoard();
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            bearingOff.RemoveChecker();

            Assert.AreEqual(0, board.Points[0].Count);
        }

        [TestMethod]
        public void RemoveChecker_LastBlue_ClearsOwner()
        {
            MatchBoardState board = CreateLastBlueBoard();
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            bearingOff.RemoveChecker();

            Assert.AreEqual(CheckerColor.None, board.Points[0].Owner);
        }

        [TestMethod]
        public void RemoveChecker_LastBlue_IncrementsRemoved()
        {
            MatchBoardState board = CreateLastBlueBoard();
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            bearingOff.RemoveChecker();

            Assert.AreEqual(15, board.BlueBorneOff);
        }

        [TestMethod]
        public void RemoveChecker_LastBlue_Wins()
        {
            MatchBoardState board = CreateLastBlueBoard();
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            bearingOff.RemoveChecker();

            Assert.IsTrue(bearingOff.HasWon());
        }

        [TestMethod]
        public void RemoveChecker_BlueOnBar_ThrowsArgumentException()
        {
            MatchBoardState board = CreateBlueBoard();
            board.Points[0].Count = 14;
            board.BlueOnBar = 1;
            var bearingOff = new MatchBearingOff(board, CheckerColor.Blue);

            Assert.Throws<ArgumentException>(() => bearingOff.RemoveChecker());
        }

        private static MatchBoardState CreateBlueBoard()
        {
            var board = new MatchBoardState();
            board.Points[0].Owner = CheckerColor.Blue;
            board.Points[0].Count = 15;

            return board;
        }

        private static MatchBoardState CreateLastBlueBoard()
        {
            var board = new MatchBoardState();
            board.Points[0].Owner = CheckerColor.Blue;
            board.Points[0].Count = 1;
            board.BlueBorneOff = 14;

            return board;
        }

        private static MatchDiceState CreateDice(int firstUses, int secondUses)
        {
            var dice = new MatchDiceState
            {
                FirstDieValue = 2,
                SecondDieValue = 5,
                FirstDieRemainingUses = firstUses,
                SecondDieRemainingUses = secondUses
            };

            return dice;
        }
    }
}
